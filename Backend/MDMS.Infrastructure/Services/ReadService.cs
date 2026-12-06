using MDMS.Application;
using MDMS.Domain;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Infrastructure.Services;

internal sealed class EfReadRepository(ApplicationDbContext db) : IReadRepository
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

    public Task<PageResponse<ZoneResponse>> GetZonesAsync(int page, int pageSize, CancellationToken ct) =>
        PageAsync(db.Zones.AsNoTracking().OrderBy(x => x.Name), page, pageSize,
            x => new ZoneResponse(x.Id, x.Name, x.Code, x.Region, x.Customers.Count), ct);

    public Task<ZoneResponse?> GetZoneAsync(int id, CancellationToken ct) =>
        db.Zones.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new ZoneResponse(x.Id, x.Name, x.Code, x.Region, x.Customers.Count))
            .SingleOrDefaultAsync(ct);

    public async Task<PageResponse<CustomerResponse>> GetCustomersAsync(int page, int pageSize, int? zoneId, string? search, CancellationToken ct)
    {
        var query = db.Customers.AsNoTracking().AsQueryable();
        if (zoneId.HasValue) query = query.Where(x => x.ZoneId == zoneId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.FullName.Contains(term) || x.CustomerNumber.Contains(term) || x.Email.Contains(term));
        }
        return await PageAsync(query.OrderBy(x => x.CustomerNumber), page, pageSize,
            x => new CustomerResponse(x.Id, x.ZoneId, x.Zone!.Name, x.CustomerNumber, x.FullName, x.Email, x.Phone, x.Address, x.CreatedAt), ct);
    }

    public Task<CustomerResponse?> GetCustomerAsync(int id, CancellationToken ct) =>
        db.Customers.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new CustomerResponse(x.Id, x.ZoneId, x.Zone!.Name, x.CustomerNumber, x.FullName, x.Email, x.Phone, x.Address, x.CreatedAt))
            .SingleOrDefaultAsync(ct);

    public Task<PageResponse<MeterResponse>> GetMetersAsync(int page, int pageSize, int? customerId, int? zoneId, CancellationToken ct)
    {
        var query = db.Meters.AsNoTracking().AsQueryable();
        if (customerId.HasValue) query = query.Where(x => x.CustomerId == customerId.Value);
        if (zoneId.HasValue) query = query.Where(x => x.Customer!.ZoneId == zoneId.Value);
        return PageAsync(query.OrderBy(x => x.SerialNumber), page, pageSize,
            x => new MeterResponse(x.Id, x.CustomerId, x.Customer!.FullName, x.SerialNumber, x.MeterType, x.Status, x.InstalledAt), ct);
    }

    public Task<MeterResponse?> GetMeterAsync(int id, CancellationToken ct) =>
        db.Meters.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new MeterResponse(x.Id, x.CustomerId, x.Customer!.FullName, x.SerialNumber, x.MeterType, x.Status, x.InstalledAt))
            .SingleOrDefaultAsync(ct);

    public Task<PageResponse<MeterReadingResponse>> GetReadingsAsync(int page, int pageSize, int? meterId, int? customerId, CancellationToken ct)
    {
        var query = db.MeterReadings.AsNoTracking().AsQueryable();
        if (meterId.HasValue) query = query.Where(x => x.MeterId == meterId.Value);
        if (customerId.HasValue) query = query.Where(x => x.Meter!.CustomerId == customerId.Value);
        return PageAsync(query.OrderByDescending(x => x.ReadAt), page, pageSize,
            x => new MeterReadingResponse(x.Id, x.MeterId, x.Meter!.SerialNumber, x.ReadAt, x.ConsumptionKwh, x.CumulativeKwh), ct);
    }

    public Task<PageResponse<BillResponse>> GetBillsAsync(int page, int pageSize, int? customerId, int? zoneId, BillStatus? status, CancellationToken ct)
    {
        var query = db.Bills.AsNoTracking().AsQueryable();
        if (customerId.HasValue) query = query.Where(x => x.CustomerId == customerId.Value);
        if (zoneId.HasValue) query = query.Where(x => x.Customer!.ZoneId == zoneId.Value);
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        return PageAsync(query.OrderByDescending(x => x.PeriodEnd), page, pageSize,
            x => new BillResponse(x.Id, x.CustomerId, x.Customer!.FullName, x.BillNumber, x.PeriodStart, x.PeriodEnd, x.IssuedAt, x.DueAt, x.ConsumptionKwh, x.Amount, x.Status), ct);
    }

    public Task<BillResponse?> GetBillAsync(int id, CancellationToken ct) =>
        db.Bills.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new BillResponse(x.Id, x.CustomerId, x.Customer!.FullName, x.BillNumber, x.PeriodStart, x.PeriodEnd, x.IssuedAt, x.DueAt, x.ConsumptionKwh, x.Amount, x.Status))
            .SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<BillDayResponse>> GetBillDaysAsync(int billId, CancellationToken ct) =>
        await db.BillDays.AsNoTracking().Where(x => x.BillId == billId).OrderBy(x => x.Date)
            .Select(x => new BillDayResponse(x.Date, x.ReadingKwh, x.ConsumptionKwh, x.Cost)).ToListAsync(ct);

    public Task<PageResponse<AlertResponse>> GetAlertsAsync(int page, int pageSize, int? zoneId, AlertStatus? status, CancellationToken ct)
    {
        var query = db.Alerts.AsNoTracking().AsQueryable();
        if (zoneId.HasValue) query = query.Where(x => x.Meter != null && x.Meter.Customer!.ZoneId == zoneId.Value);
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        return PageAsync(query.OrderByDescending(x => x.CreatedAt), page, pageSize,
            x => new AlertResponse(x.Id, x.MeterId, x.Meter == null ? null : x.Meter.SerialNumber, x.Title, x.Description, x.Severity, x.Status, x.CreatedAt), ct);
    }

    public Task<PageResponse<NotificationResponse>> GetNotificationsAsync(int page, int pageSize, int? customerId, bool? isRead, CancellationToken ct)
    {
        var query = db.Notifications.AsNoTracking().AsQueryable();
        if (customerId.HasValue) query = query.Where(x => x.CustomerId == customerId.Value);
        if (isRead.HasValue) query = query.Where(x => x.IsRead == isRead.Value);
        return PageAsync(query.OrderByDescending(x => x.CreatedAt), page, pageSize,
            x => new NotificationResponse(x.Id, x.CustomerId, x.Title, x.Message, x.Type, x.CreatedAt, x.IsRead), ct);
    }

    public Task<PageResponse<AuditLogResponse>> GetAuditLogsAsync(int page, int pageSize, string? entityType, CancellationToken ct)
    {
        var query = db.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(entityType)) query = query.Where(x => x.EntityType == entityType);
        return PageAsync(query.OrderByDescending(x => x.OccurredAt), page, pageSize,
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
            .Select(x => new BillResponse(x.Id, x.CustomerId, customer.FullName, x.BillNumber, x.PeriodStart, x.PeriodEnd, x.IssuedAt, x.DueAt, x.ConsumptionKwh, x.Amount, x.Status))
            .ToListAsync(ct);
        return new CustomerDashboardResponse(customer.Id, customer.FullName,
            await db.Meters.CountAsync(x => x.CustomerId == customerId, ct), latestReading,
            await bills.CountAsync(ct), await bills.SumAsync(x => (decimal?)x.Amount, ct) ?? 0m,
            await db.Notifications.CountAsync(x => x.CustomerId == customerId && !x.IsRead, ct), recentBills);
    }
}
