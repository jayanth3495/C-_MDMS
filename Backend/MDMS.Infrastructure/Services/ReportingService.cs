
using MDMS.Application;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Infrastructure.Services;

internal sealed class ReportingService(ApplicationDbContext db) : IReportingService
{
    public async Task<ConsumptionReportResponse> GetConsumptionAsync(
        string period,
        DateOnly startDate,
        DateOnly endDate,
        int? zoneId,
        int? customerId,
        int? meterId,
        CancellationToken ct)
    {
        // Indian Standard Time (UTC +05:30).
        var indiaOffset = TimeSpan.FromMinutes(330);

        // Convert Indian calendar-day boundaries to UTC.
        // PostgreSQL timestamp with time zone comparisons require UTC offsets.
        var start = new DateTimeOffset(
            startDate.ToDateTime(TimeOnly.MinValue),
            indiaOffset).ToUniversalTime();

        var endExclusive = new DateTimeOffset(
            endDate.AddDays(1).ToDateTime(TimeOnly.MinValue),
            indiaOffset).ToUniversalTime();

        var query = db.MeterReadings
            .AsNoTracking()
            .Where(x => x.ReadAt >= start && x.ReadAt < endExclusive);

        if (zoneId.HasValue)
        {
            query = query.Where(x => x.Meter!.ZoneId == zoneId.Value);
        }

        if (customerId.HasValue)
        {
            query = query.Where(x => x.Meter!.CustomerId == customerId.Value);
        }

        if (meterId.HasValue)
        {
            query = query.Where(x => x.MeterId == meterId.Value);
        }

        // Retrieve only readings belonging to the requested customer,
        // meter and Indian calendar-date range.
        var readings = await query
            .Select(x => new
            {
                x.ReadAt,
                x.ConsumptionKwh
            })
            .ToListAsync(ct);

        // Convert UTC timestamps to IST before grouping.
        var localReadings = readings
            .Select(x => new
            {
                ReadAt = x.ReadAt.ToOffset(indiaOffset),
                x.ConsumptionKwh
            })
            .ToList();

        var normalizedPeriod = period.Trim().ToLowerInvariant();

        List<ConsumptionBucketResponse> buckets;

        switch (normalizedPeriod)
        {
            case "day":
            {
                var grouped = localReadings
                    .GroupBy(x => x.ReadAt.Hour)
                    .ToDictionary(
                        g => g.Key,
                        g => new
                        {
                            Total = g.Sum(x => x.ConsumptionKwh),
                            Count = g.Count()
                        });

                buckets = Enumerable.Range(0, 24)
                    .Select(hour =>
                    {
                        grouped.TryGetValue(hour, out var row);

                        return new ConsumptionBucketResponse(
                            $"{hour:00}:00",
                            row?.Total ?? 0m,
                            row?.Count ?? 0);
                    })
                    .ToList();

                break;
            }

            case "week":
            {
                var grouped = localReadings
                    .GroupBy(x => DateOnly.FromDateTime(x.ReadAt.DateTime))
                    .ToDictionary(
                        g => g.Key,
                        g => new
                        {
                            Total = g.Sum(x => x.ConsumptionKwh),
                            Count = g.Count()
                        });

                buckets = Enumerable.Range(0, 7)
                    .Select(offset =>
                    {
                        var date = startDate.AddDays(offset);

                        grouped.TryGetValue(date, out var row);

                        return new ConsumptionBucketResponse(
                            date.ToString(
                                "ddd dd",
                                System.Globalization.CultureInfo.InvariantCulture),
                            row?.Total ?? 0m,
                            row?.Count ?? 0);
                    })
                    .ToList();

                break;
            }

            case "month":
            {
                var grouped = localReadings
                    .GroupBy(x => (x.ReadAt.Day - 1) / 7)
                    .ToDictionary(
                        g => g.Key,
                        g => new
                        {
                            Total = g.Sum(x => x.ConsumptionKwh),
                            Count = g.Count()
                        });

                var weekCount = (endDate.Day + 6) / 7;

                buckets = Enumerable.Range(0, weekCount)
                    .Select(index =>
                    {
                        grouped.TryGetValue(index, out var row);

                        return new ConsumptionBucketResponse(
                            $"Week {index + 1}",
                            row?.Total ?? 0m,
                            row?.Count ?? 0);
                    })
                    .ToList();

                break;
            }

            case "year":
            {
                var grouped = localReadings
                    .GroupBy(x => x.ReadAt.Month)
                    .ToDictionary(
                        g => g.Key,
                        g => new
                        {
                            Total = g.Sum(x => x.ConsumptionKwh),
                            Count = g.Count()
                        });

                buckets = Enumerable.Range(1, 12)
                    .Select(month =>
                    {
                        grouped.TryGetValue(month, out var row);

                        var label = new DateOnly(
                            startDate.Year,
                            month,
                            1).ToString(
                                "MMM",
                                System.Globalization.CultureInfo.InvariantCulture);

                        return new ConsumptionBucketResponse(
                            label,
                            row?.Total ?? 0m,
                            row?.Count ?? 0);
                    })
                    .ToList();

                break;
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(period));
        }

        return new ConsumptionReportResponse(
            normalizedPeriod,
            startDate,
            endDate,
            zoneId,
            meterId,
            buckets);
    }

    public async Task<IReadOnlyList<ZoneMapResponse>> GetEnterpriseMapAsync(
        CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;

        var monthStart = new DateTimeOffset(
            now.Year,
            now.Month,
            1,
            0,
            0,
            0,
            TimeSpan.Zero);

        var nextMonth = monthStart.AddMonths(1);

        var consumption = await db.MeterReadings
            .AsNoTracking()
            .Where(x => x.ReadAt >= monthStart && x.ReadAt < nextMonth)
            .GroupBy(x => x.Meter!.ZoneId)
            .Select(g => new
            {
                ZoneId = g.Key,
                Total = g.Sum(x => x.ConsumptionKwh)
            })
            .ToDictionaryAsync(
                x => x.ZoneId,
                x => x.Total,
                ct);

        var criticalAlerts = await db.Alerts
            .AsNoTracking()
            .Where(x =>
                x.Severity == MDMS.Domain.AlertSeverity.Critical &&
                x.Status != MDMS.Domain.AlertStatus.Resolved &&
                x.Meter != null)
            .GroupBy(x => x.Meter!.ZoneId)
            .Select(g => new
            {
                ZoneId = g.Key,
                Count = g.Count()
            })
            .ToDictionaryAsync(
                x => x.ZoneId,
                x => x.Count,
                ct);

        var zones = await db.Zones
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.Latitude,
                x.Longitude,
                CustomerCount = x.Customers.Count
            })
            .ToListAsync(ct);

        return zones
            .Select(x => new ZoneMapResponse(
                x.Id,
                x.Name,
                x.Latitude,
                x.Longitude,
                x.CustomerCount,
                consumption.GetValueOrDefault(x.Id),
                criticalAlerts.GetValueOrDefault(x.Id)))
            .ToArray();
    }
}
