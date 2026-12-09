using MDMS.Application;
using MDMS.Domain;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MDMS.Infrastructure.Services;

internal sealed class EfReadRepository(
    ApplicationDbContext db,
    IOptions<HighConsumptionAlertOptions>? highConsumptionOptions = null) : IReadRepository
{
    private static IQueryable<T> Window<T>(IQueryable<T> query, int page, int pageSize) =>
        query.Skip((page - 1) * pageSize).Take(pageSize);

    private static async Task<PageResponse<TDto>> PageAsync<TEntity, TDto>(
        IQueryable<TEntity> query, int page, int pageSize,
        System.Linq.Expressions.Expression<Func<TEntity, TDto>> selector, CancellationToken ct)
    {
        var total = await query.CountAsync(ct);
        var items = await Window(query, page, pageSize).Select(selector).ToListAsync(ct);
        return new PageResponse<TDto>(items, page, pageSize, total);
    }

    public Task<PageResponse<ZoneResponse>> GetZonesAsync(int page, int pageSize, CancellationToken ct, string? search = null, bool? isActive = null, string? sortBy = null, bool sortDescending = false)
    {
        var query = db.Zones.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Name.Contains(term) || x.Code.Contains(term) || x.Region.Contains(term));
        }
        if (isActive.HasValue) query = query.Where(x => x.IsActive == isActive.Value);
        var ordered = (sortBy?.Trim().ToLowerInvariant(), sortDescending) switch
        {
            ("code", true) => query.OrderByDescending(x => x.Code), ("code", false) => query.OrderBy(x => x.Code),
            ("region", true) => query.OrderByDescending(x => x.Region), ("region", false) => query.OrderBy(x => x.Region),
            ("customers", true) => query.OrderByDescending(x => x.Customers.Count), ("customers", false) => query.OrderBy(x => x.Customers.Count),
            ("active", true) => query.OrderByDescending(x => x.IsActive), ("active", false) => query.OrderBy(x => x.IsActive),
            ("id", true) => query.OrderByDescending(x => x.Id), ("id", false) => query.OrderBy(x => x.Id),
            (_, true) => query.OrderByDescending(x => x.Name), _ => query.OrderBy(x => x.Name)
        };
        return PageAsync(ordered.ThenBy(x => x.Id), page, pageSize,
            x => new ZoneResponse(x.Id, x.Name, x.Code, x.Region, x.Customers.Count, x.Latitude, x.Longitude, x.IsActive), ct);
    }

    public Task<ZoneResponse?> GetZoneAsync(int id, CancellationToken ct) =>
        db.Zones.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new ZoneResponse(x.Id, x.Name, x.Code, x.Region, x.Customers.Count, x.Latitude, x.Longitude, x.IsActive))
            .SingleOrDefaultAsync(ct);

    public async Task<PageResponse<CustomerResponse>> GetCustomersAsync(int page, int pageSize, int? zoneId, string? search, CancellationToken ct, bool? isActive = null, string? sortBy = null, bool sortDescending = false)
    {
        var query = db.Customers.AsNoTracking().AsQueryable();
        if (zoneId.HasValue) query = query.Where(x => x.ZoneId == zoneId.Value);
        if (isActive.HasValue) query = query.Where(x => x.IsActive == isActive.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.FullName.Contains(term) || x.CustomerNumber.Contains(term) || x.Email.Contains(term));
        }
        var ordered = (sortBy?.Trim().ToLowerInvariant(), sortDescending) switch
        {
            ("name", true) => query.OrderByDescending(x => x.FullName), ("name", false) => query.OrderBy(x => x.FullName),
            ("email", true) => query.OrderByDescending(x => x.Email), ("email", false) => query.OrderBy(x => x.Email),
            ("zone", true) => query.OrderByDescending(x => x.ZoneId), ("zone", false) => query.OrderBy(x => x.ZoneId),
            ("created", true) => query.OrderByDescending(x => x.CreatedAt), ("created", false) => query.OrderBy(x => x.CreatedAt),
            ("active", true) => query.OrderByDescending(x => x.IsActive), ("active", false) => query.OrderBy(x => x.IsActive),
            ("id", true) => query.OrderByDescending(x => x.Id), ("id", false) => query.OrderBy(x => x.Id),
            (_, true) => query.OrderByDescending(x => x.CustomerNumber), _ => query.OrderBy(x => x.CustomerNumber)
        };
        return await PageAsync(ordered.ThenBy(x => x.Id), page, pageSize,
            x => new CustomerResponse(x.Id, x.ZoneId, x.Zone!.Name, x.CustomerNumber, x.FullName, x.Email, x.Phone, x.Address, x.CreatedAt, x.IsActive), ct);
    }

    public Task<CustomerResponse?> GetCustomerAsync(int id, CancellationToken ct) =>
        db.Customers.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new CustomerResponse(x.Id, x.ZoneId, x.Zone!.Name, x.CustomerNumber, x.FullName, x.Email, x.Phone, x.Address, x.CreatedAt, x.IsActive))
            .SingleOrDefaultAsync(ct);

    public Task<PageResponse<MeterResponse>> GetMetersAsync(int page, int pageSize, int? customerId, int? zoneId, CancellationToken ct, string? search = null, MeterStatus? status = null, string? sortBy = null, bool sortDescending = false)
    {
        var query = db.Meters.AsNoTracking().AsQueryable();
        if (customerId.HasValue) query = query.Where(x => x.CustomerId == customerId.Value);
        if (zoneId.HasValue) query = query.Where(x => x.Customer!.ZoneId == zoneId.Value);
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.SerialNumber.Contains(term) || x.Customer!.FullName.Contains(term));
        }
        var ordered = (sortBy?.Trim().ToLowerInvariant(), sortDescending) switch
        {
            ("status", true) => query.OrderByDescending(x => x.Status), ("status", false) => query.OrderBy(x => x.Status),
            ("customer", true) => query.OrderByDescending(x => x.Customer!.FullName), ("customer", false) => query.OrderBy(x => x.Customer!.FullName),
            ("zone", true) => query.OrderByDescending(x => x.ZoneId), ("zone", false) => query.OrderBy(x => x.ZoneId),
            ("installed", true) => query.OrderByDescending(x => x.InstalledAt), ("installed", false) => query.OrderBy(x => x.InstalledAt),
            ("id", true) => query.OrderByDescending(x => x.Id), ("id", false) => query.OrderBy(x => x.Id),
            (_, true) => query.OrderByDescending(x => x.SerialNumber), _ => query.OrderBy(x => x.SerialNumber)
        };
        return PageAsync(ordered.ThenBy(x => x.Id), page, pageSize,
            x => new MeterResponse(x.Id, x.CustomerId, x.Customer!.FullName, x.ZoneId, x.Zone!.Name, x.SerialNumber, x.MeterType, x.Status, x.InstalledAt), ct);
    }

    public Task<MeterResponse?> GetMeterAsync(int id, CancellationToken ct) =>
        db.Meters.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new MeterResponse(x.Id, x.CustomerId, x.Customer!.FullName, x.ZoneId, x.Zone!.Name, x.SerialNumber, x.MeterType, x.Status, x.InstalledAt))
            .SingleOrDefaultAsync(ct);

    public Task<PageResponse<MeterReadingResponse>> GetReadingsAsync(int page, int pageSize, int? meterId, int? customerId, CancellationToken ct, DateTimeOffset? fromUtc = null, DateTimeOffset? toExclusiveUtc = null)
    {
        var query = db.MeterReadings.AsNoTracking().AsQueryable();
        if (meterId.HasValue) query = query.Where(x => x.MeterId == meterId.Value);
        if (customerId.HasValue) query = query.Where(x => x.Meter!.CustomerId == customerId.Value);
        if (fromUtc.HasValue)
        {
            var normalizedFromUtc = fromUtc.Value.ToUniversalTime();
            query = query.Where(x => x.ReadAt >= normalizedFromUtc);
        }
        if (toExclusiveUtc.HasValue)
        {
            var normalizedToExclusiveUtc = toExclusiveUtc.Value.ToUniversalTime();
            query = query.Where(x => x.ReadAt < normalizedToExclusiveUtc);
        }
        // Id tie-breaker keeps pagination stable when readings share a timestamp.
        return PageAsync(query.OrderByDescending(x => x.ReadAt).ThenByDescending(x => x.Id), page, pageSize,
            x => new MeterReadingResponse(x.Id, x.MeterId, x.Meter!.SerialNumber, x.ReadAt, x.ConsumptionKwh, x.CumulativeKwh), ct);
    }

    public Task<PageResponse<BillResponse>> GetBillsAsync(int page, int pageSize, int? customerId, int? zoneId, BillStatus? status, CancellationToken ct, string? search = null, int? month = null, int? year = null, string? sortBy = null, bool sortDescending = false)
    {
        var query = db.Bills.AsNoTracking().AsQueryable();
        if (customerId.HasValue) query = query.Where(x => x.CustomerId == customerId.Value);
        if (zoneId.HasValue) query = query.Where(x => x.Customer!.ZoneId == zoneId.Value);
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        if (month.HasValue) query = query.Where(x => x.PeriodEnd.Month == month.Value);
        if (year.HasValue) query = query.Where(x => x.PeriodEnd.Year == year.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.BillNumber.Contains(term) || x.Customer!.FullName.Contains(term));
        }
        var ordered = (sortBy?.Trim().ToLowerInvariant(), sortDescending) switch
        {
            ("customer", true) => query.OrderByDescending(x => x.Customer!.FullName), ("customer", false) => query.OrderBy(x => x.Customer!.FullName),
            ("number", true) => query.OrderByDescending(x => x.BillNumber), ("number", false) => query.OrderBy(x => x.BillNumber),
            ("amount", true) => query.OrderByDescending(x => x.Amount), ("amount", false) => query.OrderBy(x => x.Amount),
            ("due", true) => query.OrderByDescending(x => x.DueAt), ("due", false) => query.OrderBy(x => x.DueAt),
            ("status", true) => query.OrderByDescending(x => x.Status), ("status", false) => query.OrderBy(x => x.Status),
            (_, false) => query.OrderBy(x => x.PeriodEnd), _ => query.OrderByDescending(x => x.PeriodEnd)
        };
        return PageAsync(ordered.ThenBy(x => x.Id), page, pageSize,
            x => new BillResponse(x.Id, x.CustomerId, x.Customer!.FullName, x.BillNumber, x.PeriodStart, x.PeriodEnd, x.IssuedAt, x.DueAt, x.ConsumptionKwh, x.Amount, x.Status)
            {
                MeterId = x.MeterId,
                MeterNumber = x.Meter == null ? null : x.Meter.SerialNumber,
                OpeningReading = x.OpeningReading,
                ClosingReading = x.ClosingReading,
                TariffPerKwh = x.TariffPerKwh,
                GeneratedAt = x.IssuedAt
            }, ct);
    }

    public Task<BillResponse?> GetBillAsync(int id, CancellationToken ct) =>
        db.Bills.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new BillResponse(x.Id, x.CustomerId, x.Customer!.FullName, x.BillNumber, x.PeriodStart, x.PeriodEnd, x.IssuedAt, x.DueAt, x.ConsumptionKwh, x.Amount, x.Status)
            {
                MeterId = x.MeterId,
                MeterNumber = x.Meter == null ? null : x.Meter.SerialNumber,
                OpeningReading = x.OpeningReading,
                ClosingReading = x.ClosingReading,
                TariffPerKwh = x.TariffPerKwh,
                GeneratedAt = x.IssuedAt
            })
            .SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<BillDayResponse>> GetBillDaysAsync(int billId, CancellationToken ct) =>
        await db.BillDays.AsNoTracking().Where(x => x.BillId == billId).OrderBy(x => x.Date)
            .Select(x => new BillDayResponse(x.Date, x.ReadingKwh, x.ConsumptionKwh, x.Cost)).ToListAsync(ct);

    public Task<PageResponse<AlertResponse>> GetAlertsAsync(int page, int pageSize, int? zoneId, AlertStatus? status, CancellationToken ct, AlertSeverity? severity = null, int? meterId = null, string? search = null, DateTimeOffset? from = null, DateTimeOffset? to = null, string? sortBy = null, bool sortDescending = false, int? customerId = null, AlertType? type = null)
    {
        var query = db.Alerts.AsNoTracking().AsQueryable();
        if (zoneId.HasValue) query = query.Where(x => x.ZoneId == zoneId.Value || (x.Meter != null && x.Meter.ZoneId == zoneId.Value));
        if (customerId.HasValue) query = query.Where(x => x.Meter != null && x.Meter.CustomerId == customerId.Value);
        if (type.HasValue) query = query.Where(x => x.Type == type.Value);
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        if (severity.HasValue) query = query.Where(x => x.Severity == severity.Value);
        if (meterId.HasValue) query = query.Where(x => x.MeterId == meterId.Value);
        if (from.HasValue) query = query.Where(x => x.CreatedAt >= from.Value);
        if (to.HasValue) query = query.Where(x => x.CreatedAt <= to.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Title.Contains(term) || x.Description.Contains(term));
        }
        var ordered = (sortBy?.Trim().ToLowerInvariant(), sortDescending) switch
        {
            ("severity", true) => query.OrderByDescending(x => x.Severity), ("severity", false) => query.OrderBy(x => x.Severity),
            ("status", true) => query.OrderByDescending(x => x.Status), ("status", false) => query.OrderBy(x => x.Status),
            ("title", true) => query.OrderByDescending(x => x.Title), ("title", false) => query.OrderBy(x => x.Title),
            ("createdat", true) => query.OrderByDescending(x => x.CreatedAt), ("createdat", false) => query.OrderBy(x => x.CreatedAt),
            ("consumptionkwh", true) => query.OrderByDescending(x => x.ConsumptionKwh), ("consumptionkwh", false) => query.OrderBy(x => x.ConsumptionKwh),
            ("thresholdkwh", true) => query.OrderByDescending(x => x.ThresholdKwh), ("thresholdkwh", false) => query.OrderBy(x => x.ThresholdKwh),
            ("meterserialnumber", true) => query.OrderByDescending(x => x.Meter!.SerialNumber), ("meterserialnumber", false) => query.OrderBy(x => x.Meter!.SerialNumber),
            ("periodstart", true) => query.OrderByDescending(x => x.PeriodStart), ("periodstart", false) => query.OrderBy(x => x.PeriodStart),
            ("periodend", true) => query.OrderByDescending(x => x.PeriodEnd), ("periodend", false) => query.OrderBy(x => x.PeriodEnd),
            (_, false) => query.OrderBy(x => x.CreatedAt), _ => query.OrderByDescending(x => x.CreatedAt)
        };
        return PageAsync(ordered.ThenBy(x => x.Id), page, pageSize,
            x => new AlertResponse(x.Id, x.MeterId, x.Meter == null ? null : x.Meter.SerialNumber, x.Title, x.Description, x.Severity, x.Status, x.CreatedAt)
            {
                Type = x.Type,
                CustomerId = x.Meter == null ? null : x.Meter.CustomerId,
                ZoneId = x.Meter == null ? null : x.Meter.ZoneId,
                ConsumptionKwh = x.ConsumptionKwh,
                ThresholdKwh = x.ThresholdKwh,
                PeriodStart = x.PeriodStart,
                PeriodEnd = x.PeriodEnd
            }, ct);
    }

    public Task<PageResponse<NotificationResponse>> GetNotificationsAsync(int page, int pageSize, int? customerId, int? zoneId, bool? isRead, CancellationToken ct, string? search = null, string? sortBy = null, bool sortDescending = true)
    {
        var query = db.Notifications.AsNoTracking().AsQueryable();
        if (customerId.HasValue) query = query.Where(x => x.CustomerId == customerId.Value);
        if (zoneId.HasValue) query = query.Where(x => x.Customer!.ZoneId == zoneId.Value);
        if (isRead.HasValue) query = query.Where(x => x.IsRead == isRead.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Title.Contains(term) || x.Message.Contains(term));
        }
        var ordered = (sortBy?.Trim().ToLowerInvariant(), sortDescending) switch
        {
            ("title", true) => query.OrderByDescending(x => x.Title), ("title", false) => query.OrderBy(x => x.Title),
            ("type", true) => query.OrderByDescending(x => x.Type), ("type", false) => query.OrderBy(x => x.Type),
            ("read", true) => query.OrderByDescending(x => x.IsRead), ("read", false) => query.OrderBy(x => x.IsRead),
            (_, false) => query.OrderBy(x => x.CreatedAt), _ => query.OrderByDescending(x => x.CreatedAt)
        };
        return PageAsync(ordered.ThenBy(x => x.Id), page, pageSize,
            x => new NotificationResponse(x.Id, x.CustomerId, x.Title, x.Message, x.Type, x.CreatedAt, x.IsRead), ct);
    }

    public async Task<UnifiedNotificationsResponse> GetUnifiedNotificationsAsync(
        int customerId,
        int page,
        int pageSize,
        CancellationToken ct,
        string? type = null,
        bool? isRead = null,
        string? search = null,
        string? sortBy = null,
        bool sortDescending = true)
    {
        var notifications = await db.Notifications
            .AsNoTracking()
            .Where(x => x.CustomerId == customerId)
            .Select(x => new NotificationResponse(x.Id, x.CustomerId, x.Title, x.Message, x.Type, x.CreatedAt, x.IsRead))
            .ToListAsync(ct);

        var highConsumptionAlerts = await db.Alerts
            .AsNoTracking()
            .Where(x => x.Type == AlertType.HighConsumption && x.Meter != null && x.Meter.CustomerId == customerId)
            .Select(x => new AlertResponse(
                x.Id,
                x.MeterId,
                x.Meter == null ? null : x.Meter.SerialNumber,
                x.Title,
                x.Description,
                x.Severity,
                x.Status,
                x.CreatedAt)
            {
                Type = x.Type,
                CustomerId = x.Meter == null ? null : x.Meter.CustomerId,
                ZoneId = x.Meter == null ? null : x.Meter.ZoneId,
                ConsumptionKwh = x.ConsumptionKwh,
                ThresholdKwh = x.ThresholdKwh,
                PeriodStart = x.PeriodStart,
                PeriodEnd = x.PeriodEnd
            })
            .ToListAsync(ct);

        if (highConsumptionAlerts.Any(x => !x.ThresholdKwh.HasValue))
        {
            var zoneThresholds = await db.ZoneSettings
                .AsNoTracking()
                .ToDictionaryAsync(x => x.ZoneId, x => x.HighConsumptionThreshold, ct);
            var configuredThreshold = highConsumptionOptions?.Value.HighConsumptionThresholdKwh ?? 0m;
            var defaultThreshold = configuredThreshold > 0m
                ? configuredThreshold
                : 200m;

            highConsumptionAlerts = highConsumptionAlerts
                .Select(alert => alert.ThresholdKwh.HasValue
                    ? alert
                    : alert with
                    {
                        ThresholdKwh = alert.ZoneId.HasValue && zoneThresholds.TryGetValue(alert.ZoneId.Value, out var zoneThreshold) && zoneThreshold > 0m
                            ? zoneThreshold
                            : defaultThreshold
                    })
                .ToList();
        }

        return UnifiedNotificationBuilder.Build(
            notifications,
            highConsumptionAlerts,
            page,
            pageSize,
            type,
            isRead,
            search,
            sortBy,
            sortDescending);
    }

    public Task<PageResponse<AuditLogResponse>> GetAuditLogsAsync(int page, int pageSize, string? entityType, CancellationToken ct, string? actor = null, string? action = null, DateTimeOffset? from = null, DateTimeOffset? to = null, string? sortBy = null, bool sortDescending = false, string? search = null)
    {
        var query = db.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(entityType)) query = query.Where(x => x.EntityType == entityType);
        if (!string.IsNullOrWhiteSpace(actor)) query = query.Where(x => x.Actor.Contains(actor.Trim()));
        if (!string.IsNullOrWhiteSpace(action)) query = query.Where(x => x.Action.Contains(action.Trim()));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Actor.Contains(term) || x.Action.Contains(term) || x.EntityType.Contains(term) || x.EntityId.Contains(term) || x.Details.Contains(term));
        }
        if (from.HasValue) query = query.Where(x => x.OccurredAt >= from.Value);
        if (to.HasValue) query = query.Where(x => x.OccurredAt <= to.Value);
        var ordered = (sortBy?.Trim().ToLowerInvariant(), sortDescending) switch
        {
            ("actor", true) => query.OrderByDescending(x => x.Actor), ("actor", false) => query.OrderBy(x => x.Actor),
            ("action", true) => query.OrderByDescending(x => x.Action), ("action", false) => query.OrderBy(x => x.Action),
            ("resource", true) => query.OrderByDescending(x => x.EntityType), ("resource", false) => query.OrderBy(x => x.EntityType),
            ("id", true) => query.OrderByDescending(x => x.Id), ("id", false) => query.OrderBy(x => x.Id),
            (_, false) => query.OrderBy(x => x.OccurredAt), _ => query.OrderByDescending(x => x.OccurredAt)
        };
        return PageAsync(ordered.ThenBy(x => x.Id), page, pageSize,
            x => new AuditLogResponse(x.Id, x.Actor, x.Action, x.EntityType, x.EntityId, x.Details, x.OccurredAt), ct);
    }

    public async Task<IReadOnlyList<SettingResponse>> GetSettingsAsync(CancellationToken ct) =>
        await db.Settings.AsNoTracking().OrderBy(x => x.Key)
            .Select(x => new SettingResponse(x.Key, x.Value, x.Description, x.UpdatedAt)).ToListAsync(ct);

    public Task<ZoneSettingResponse?> GetZoneSettingsAsync(int zoneId, CancellationToken ct) =>
        db.ZoneSettings.AsNoTracking().Where(x => x.ZoneId == zoneId)
            .Select(x => new ZoneSettingResponse(x.ZoneId, x.HighConsumptionThreshold, x.LowConsumptionThreshold,
                x.AbnormalReadingFrequencyDays, x.InactiveMeterDurationDays, x.EmailNotificationsEnabled, x.SmsNotificationsEnabled))
            .SingleOrDefaultAsync(ct);

    public Task<EnterpriseSettingResponse?> GetEnterpriseSettingsAsync(CancellationToken ct) =>
        db.EnterpriseSettings.AsNoTracking()
            .Select(x => new EnterpriseSettingResponse(x.DataRetentionDays, x.AutoLogoutMinutes, x.AuditLogRetentionDays,
                x.TimeZone, x.DefaultLanguage, x.Currency, x.EmailNotificationsEnabled, x.SmsNotificationsEnabled))
            .SingleOrDefaultAsync(ct);

    public Task<PageResponse<PreferenceResponse>> GetPreferencesAsync(int page, int pageSize, int? customerId, CancellationToken ct)
    {
        var query = db.CustomerPreferences.AsNoTracking().AsQueryable();
        if (customerId.HasValue) query = query.Where(x => x.CustomerId == customerId.Value);
        return PageAsync(query.OrderBy(x => x.CustomerId).ThenBy(x => x.Key), page, pageSize,
            x => new PreferenceResponse(x.CustomerId, x.Key, x.Value), ct);
    }

    public async Task<AdminDashboardResponse> GetAdminDashboardAsync(CancellationToken ct)
    {
        var zones = await GetZonesAsync(1, 100, ct);
        var openAlerts = await db.Alerts.CountAsync(x => x.Status == AlertStatus.Open, ct);
        var overdue = db.Bills.Where(x => x.Status == BillStatus.Overdue);
        var outstanding = db.Bills.Where(x => x.Status != BillStatus.Paid);
        return new AdminDashboardResponse(
            await db.Zones.CountAsync(ct), await db.Customers.CountAsync(ct), await db.Meters.CountAsync(ct),
            await db.Meters.CountAsync(x => x.Status == MeterStatus.Active, ct), openAlerts,
            await overdue.CountAsync(ct), await outstanding.SumAsync(x => (decimal?)x.Amount, ct) ?? 0m, zones.Items);
    }

    public async Task<ZoneDashboardResponse?> GetZoneDashboardAsync(int zoneId, CancellationToken ct)
    {
        var zone = await db.Zones.AsNoTracking().SingleOrDefaultAsync(x => x.Id == zoneId, ct);
        if (zone is null) return null;
        var meters = db.Meters.Where(x => x.Customer!.ZoneId == zoneId);
        var unpaid = db.Bills.Where(x => x.Customer!.ZoneId == zoneId && x.Status != BillStatus.Paid);
        return new ZoneDashboardResponse(zoneId, zone.Name,
            await db.Customers.CountAsync(x => x.ZoneId == zoneId, ct), await meters.CountAsync(ct),
            await meters.CountAsync(x => x.Status == MeterStatus.Active, ct),
            await db.Alerts.CountAsync(x => x.Status == AlertStatus.Open && x.Meter != null && x.Meter.Customer!.ZoneId == zoneId, ct),
            await unpaid.CountAsync(ct), await unpaid.SumAsync(x => (decimal?)x.Amount, ct) ?? 0m);
    }

    public async Task<CustomerDashboardResponse?> GetCustomerDashboardAsync(int customerId, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().Where(x => x.Id == customerId)
            .Select(x => new { x.Id, x.FullName }).SingleOrDefaultAsync(ct);
        if (customer is null) return null;
        var bills = db.Bills.Where(x => x.CustomerId == customerId && x.Status != BillStatus.Paid);
        var latestReading = await db.MeterReadings.AsNoTracking()
            .Where(x => x.Meter!.CustomerId == customerId).OrderByDescending(x => x.ReadAt)
            .Select(x => (decimal?)x.ConsumptionKwh).FirstOrDefaultAsync(ct) ?? 0m;
        var recentBills = await db.Bills.AsNoTracking().Where(x => x.CustomerId == customerId)
            .OrderByDescending(x => x.PeriodEnd).Take(5)
            .Select(x => new BillResponse(x.Id, x.CustomerId, customer.FullName, x.BillNumber, x.PeriodStart, x.PeriodEnd, x.IssuedAt, x.DueAt, x.ConsumptionKwh, x.Amount, x.Status)
            {
                MeterId = x.MeterId,
                MeterNumber = x.Meter == null ? null : x.Meter.SerialNumber,
                OpeningReading = x.OpeningReading,
                ClosingReading = x.ClosingReading,
                TariffPerKwh = x.TariffPerKwh,
                GeneratedAt = x.IssuedAt
            })
            .ToListAsync(ct);
        // Latest daily consumption: sum every meter's readings on the India calendar date
        // of the customer's most recent reading, so multi-meter customers are totalled correctly.
        var customerReadings = db.MeterReadings.AsNoTracking().Where(x => x.Meter!.CustomerId == customerId);
        var latestReadAt = await customerReadings.MaxAsync(x => (DateTimeOffset?)x.ReadAt, ct);
        DateOnly? latestReadingDate = null;
        decimal? latestDailyConsumption = null;
        if (latestReadAt is DateTimeOffset latest)
        {
            latestReadingDate = IndiaCalendar.ToLocalDate(latest);
            var (dayStart, dayEnd) = IndiaCalendar.ToUtcRange(latestReadingDate.Value, latestReadingDate.Value);
            latestDailyConsumption = await customerReadings
                .Where(x => x.ReadAt >= dayStart && x.ReadAt < dayEnd)
                .SumAsync(x => x.ConsumptionKwh, ct);
        }
        return new CustomerDashboardResponse(customer.Id, customer.FullName,
            await db.Meters.CountAsync(x => x.CustomerId == customerId, ct), latestReading,
            await bills.CountAsync(ct), await bills.SumAsync(x => (decimal?)x.Amount, ct) ?? 0m,
            await db.Notifications.CountAsync(x => x.CustomerId == customerId && !x.IsRead, ct), recentBills)
        {
            LatestReadingDate = latestReadingDate,
            LatestDailyConsumptionKwh = latestDailyConsumption
        };
    }
}
