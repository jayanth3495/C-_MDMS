namespace MDMS.Application;

/// <summary>Application query service that delegates read operations to persistence.</summary>
public sealed class ReadService(IReadRepository repository) : IReadService
{
    public Task<PageResponse<ZoneResponse>> GetZonesAsync(int page, int pageSize, CancellationToken ct, string? search = null, bool? isActive = null, string? sortBy = null, bool sortDescending = false) => repository.GetZonesAsync(page, pageSize, ct, search, isActive, sortBy, sortDescending);
    public Task<ZoneResponse?> GetZoneAsync(int id, CancellationToken ct) => repository.GetZoneAsync(id, ct);
    public Task<PageResponse<CustomerResponse>> GetCustomersAsync(int page, int pageSize, int? zoneId, string? search, CancellationToken ct, bool? isActive = null, string? sortBy = null, bool sortDescending = false) => repository.GetCustomersAsync(page, pageSize, zoneId, search, ct, isActive, sortBy, sortDescending);
    public Task<CustomerResponse?> GetCustomerAsync(int id, CancellationToken ct) => repository.GetCustomerAsync(id, ct);
    public Task<PageResponse<MeterResponse>> GetMetersAsync(int page, int pageSize, int? customerId, int? zoneId, CancellationToken ct, string? search = null, MDMS.Domain.MeterStatus? status = null, string? sortBy = null, bool sortDescending = false) => repository.GetMetersAsync(page, pageSize, customerId, zoneId, ct, search, status, sortBy, sortDescending);
    public Task<MeterResponse?> GetMeterAsync(int id, CancellationToken ct) => repository.GetMeterAsync(id, ct);
    public Task<PageResponse<MeterReadingResponse>> GetReadingsAsync(int page, int pageSize, int? meterId, int? customerId, CancellationToken ct, DateTimeOffset? fromUtc = null, DateTimeOffset? toExclusiveUtc = null) => repository.GetReadingsAsync(page, pageSize, meterId, customerId, ct, fromUtc, toExclusiveUtc);
    public Task<PageResponse<BillResponse>> GetBillsAsync(int page, int pageSize, int? customerId, int? zoneId, MDMS.Domain.BillStatus? status, CancellationToken ct, string? search = null, int? month = null, int? year = null, string? sortBy = null, bool sortDescending = false) => repository.GetBillsAsync(page, pageSize, customerId, zoneId, status, ct, search, month, year, sortBy, sortDescending);
    public Task<BillResponse?> GetBillAsync(int id, CancellationToken ct) => repository.GetBillAsync(id, ct);
    public Task<IReadOnlyList<BillDayResponse>> GetBillDaysAsync(int billId, CancellationToken ct) => repository.GetBillDaysAsync(billId, ct);
    public Task<PageResponse<AlertResponse>> GetAlertsAsync(int page, int pageSize, int? zoneId, MDMS.Domain.AlertStatus? status, CancellationToken ct, MDMS.Domain.AlertSeverity? severity = null, int? meterId = null, string? search = null, DateTimeOffset? from = null, DateTimeOffset? to = null, string? sortBy = null, bool sortDescending = false, int? customerId = null, MDMS.Domain.AlertType? type = null) => repository.GetAlertsAsync(page, pageSize, zoneId, status, ct, severity, meterId, search, from, to, sortBy, sortDescending, customerId, type);
    public Task<PageResponse<NotificationResponse>> GetNotificationsAsync(int page, int pageSize, int? customerId, int? zoneId, bool? isRead, CancellationToken ct, string? search = null, string? sortBy = null, bool sortDescending = true) => repository.GetNotificationsAsync(page, pageSize, customerId, zoneId, isRead, ct, search, sortBy, sortDescending);
    public Task<UnifiedNotificationsResponse> GetUnifiedNotificationsAsync(int customerId, int page, int pageSize, CancellationToken ct, string? type = null, bool? isRead = null, string? search = null, string? sortBy = null, bool sortDescending = true) => repository.GetUnifiedNotificationsAsync(customerId, page, pageSize, ct, type, isRead, search, sortBy, sortDescending);
    public Task<PageResponse<AuditLogResponse>> GetAuditLogsAsync(int page, int pageSize, string? entityType, CancellationToken ct, string? actor = null, string? action = null, DateTimeOffset? from = null, DateTimeOffset? to = null, string? sortBy = null, bool sortDescending = false, string? search = null) => repository.GetAuditLogsAsync(page, pageSize, entityType, ct, actor, action, from, to, sortBy, sortDescending, search);
    public Task<IReadOnlyList<SettingResponse>> GetSettingsAsync(CancellationToken ct) => repository.GetSettingsAsync(ct);
    public Task<ZoneSettingResponse?> GetZoneSettingsAsync(int zoneId, CancellationToken ct) => repository.GetZoneSettingsAsync(zoneId, ct);
    public Task<EnterpriseSettingResponse?> GetEnterpriseSettingsAsync(CancellationToken ct) => repository.GetEnterpriseSettingsAsync(ct);
    public Task<PageResponse<PreferenceResponse>> GetPreferencesAsync(int page, int pageSize, int? customerId, CancellationToken ct) => repository.GetPreferencesAsync(page, pageSize, customerId, ct);
    public Task<AdminDashboardResponse> GetAdminDashboardAsync(CancellationToken ct) => repository.GetAdminDashboardAsync(ct);
    public Task<ZoneDashboardResponse?> GetZoneDashboardAsync(int zoneId, CancellationToken ct) => repository.GetZoneDashboardAsync(zoneId, ct);
    public Task<CustomerDashboardResponse?> GetCustomerDashboardAsync(int customerId, CancellationToken ct) => repository.GetCustomerDashboardAsync(customerId, ct);
}
