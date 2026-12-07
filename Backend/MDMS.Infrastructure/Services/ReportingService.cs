using MDMS.Application;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Infrastructure.Services;

internal sealed class ReportingService(ApplicationDbContext db) : IReportingService
{
    public async Task<ConsumptionReportResponse> GetConsumptionAsync(string period, DateOnly startDate, DateOnly endDate,
        int? zoneId, int? customerId, int? meterId, CancellationToken ct)
    {
        var start = new DateTimeOffset(startDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        var endExclusive = new DateTimeOffset(endDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        var query = db.MeterReadings.AsNoTracking()
            .Where(x => x.ReadAt >= start && x.ReadAt < endExclusive);
        if (zoneId.HasValue) query = query.Where(x => x.Meter!.ZoneId == zoneId.Value);
        if (customerId.HasValue) query = query.Where(x => x.Meter!.CustomerId == customerId.Value);
        if (meterId.HasValue) query = query.Where(x => x.MeterId == meterId.Value);

        List<ConsumptionBucketResponse> buckets;
        switch (period.Trim().ToLowerInvariant())
        {
            case "day":
            {
                var grouped = await query.GroupBy(x => x.ReadAt.Hour)
                    .Select(g => new { Key = g.Key, Total = g.Sum(x => x.ConsumptionKwh), Count = g.Count() }).ToListAsync(ct);
                buckets = Enumerable.Range(0, 24).Select(hour =>
                {
                    var row = grouped.SingleOrDefault(x => x.Key == hour);
                    return new ConsumptionBucketResponse($"{hour:00}:00", row?.Total ?? 0m, row?.Count ?? 0);
                }).ToList();
                break;
            }
            case "week":
            {
                var grouped = await query.GroupBy(x => new { x.ReadAt.Year, x.ReadAt.Month, x.ReadAt.Day })
                    .Select(g => new { g.Key.Year, g.Key.Month, g.Key.Day, Total = g.Sum(x => x.ConsumptionKwh), Count = g.Count() }).ToListAsync(ct);
                var byDate = grouped.ToDictionary(x => new DateOnly(x.Year, x.Month, x.Day));
                buckets = Enumerable.Range(0, 7).Select(offset =>
                {
                    var date = startDate.AddDays(offset);
                    byDate.TryGetValue(date, out var row);
                    return new ConsumptionBucketResponse(date.ToString("ddd dd", System.Globalization.CultureInfo.InvariantCulture), row?.Total ?? 0m, row?.Count ?? 0);
                }).ToList();
                break;
            }
            case "month":
            {
                var grouped = await query.GroupBy(x => (x.ReadAt.Day - 1) / 7)
                    .Select(g => new { Key = g.Key, Total = g.Sum(x => x.ConsumptionKwh), Count = g.Count() }).ToListAsync(ct);
                var weekCount = (endDate.Day + 6) / 7;
                buckets = Enumerable.Range(0, weekCount).Select(index =>
                {
                    var row = grouped.SingleOrDefault(x => x.Key == index);
                    return new ConsumptionBucketResponse($"Week {index + 1}", row?.Total ?? 0m, row?.Count ?? 0);
                }).ToList();
                break;
            }
            case "year":
            {
                var grouped = await query.GroupBy(x => x.ReadAt.Month)
                    .Select(g => new { Key = g.Key, Total = g.Sum(x => x.ConsumptionKwh), Count = g.Count() }).ToListAsync(ct);
                buckets = Enumerable.Range(1, 12).Select(month =>
                {
                    var row = grouped.SingleOrDefault(x => x.Key == month);
                    var label = new DateOnly(startDate.Year, month, 1).ToString("MMM", System.Globalization.CultureInfo.InvariantCulture);
                    return new ConsumptionBucketResponse(label, row?.Total ?? 0m, row?.Count ?? 0);
                }).ToList();
                break;
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(period));
        }

        return new ConsumptionReportResponse(period.Trim().ToLowerInvariant(), startDate, endDate, zoneId, meterId, buckets);
    }

    public async Task<IReadOnlyList<ZoneMapResponse>> GetEnterpriseMapAsync(CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var nextMonth = monthStart.AddMonths(1);
        var consumption = await db.MeterReadings.AsNoTracking()
            .Where(x => x.ReadAt >= monthStart && x.ReadAt < nextMonth)
            .GroupBy(x => x.Meter!.ZoneId)
            .Select(g => new { ZoneId = g.Key, Total = g.Sum(x => x.ConsumptionKwh) })
            .ToDictionaryAsync(x => x.ZoneId, x => x.Total, ct);
        var criticalAlerts = await db.Alerts.AsNoTracking()
            .Where(x => x.Severity == MDMS.Domain.AlertSeverity.Critical && x.Status != MDMS.Domain.AlertStatus.Resolved && x.Meter != null)
            .GroupBy(x => x.Meter!.ZoneId)
            .Select(g => new { ZoneId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ZoneId, x => x.Count, ct);
        var zones = await db.Zones.AsNoTracking().OrderBy(x => x.Name)
            .Select(x => new { x.Id, x.Name, x.Latitude, x.Longitude, CustomerCount = x.Customers.Count })
            .ToListAsync(ct);
        return zones.Select(x => new ZoneMapResponse(x.Id, x.Name, x.Latitude, x.Longitude, x.CustomerCount,
            consumption.GetValueOrDefault(x.Id), criticalAlerts.GetValueOrDefault(x.Id))).ToArray();
    }
}
