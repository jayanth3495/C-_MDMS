namespace MDMS.Application;

/// <summary>Application query service that delegates read operations to persistence.</summary>
public sealed class ReadService(IReadRepository repository) : IReadService
{
    public Task<PageResponse<ZoneResponse>> GetZonesAsync(int page, int pageSize, CancellationToken ct) => repository.GetZonesAsync(page, pageSize, ct);
    public Task<ZoneResponse?> GetZoneAsync(int id, CancellationToken ct) => repository.GetZoneAsync(id, ct);
    public Task<PageResponse<CustomerResponse>> GetCustomersAsync(int page, int pageSize, int? zoneId, string? search, CancellationToken ct) => repository.GetCustomersAsync(page, pageSize, zoneId, search, ct);
    public Task<CustomerResponse?> GetCustomerAsync(int id, CancellationToken ct) => repository.GetCustomerAsync(id, ct);
    public Task<PageResponse<MeterResponse>> GetMetersAsync(int page, int pageSize, int? customerId, int? zoneId, CancellationToken ct) => repository.GetMetersAsync(page, pageSize, customerId, zoneId, ct);
    public Task<MeterResponse?> GetMeterAsync(int id, CancellationToken ct) => repository.GetMeterAsync(id, ct);
    public Task<PageResponse<MeterReadingResponse>> GetReadingsAsync(int page, int pageSize, int? meterId, int? customerId, CancellationToken ct) => repository.GetReadingsAsync(page, pageSize, meterId, customerId, ct);
    public Task<PageResponse<BillResponse>> GetBillsAsync(int page, int pageSize, int? customerId, int? zoneId, MDMS.Domain.BillStatus? status, CancellationToken ct) => repository.GetBillsAsync(page, pageSize, customerId, zoneId, status, ct);
    public Task<BillResponse?> GetBillAsync(int id, CancellationToken ct) => repository.GetBillAsync(id, ct);
    public Task<IReadOnlyList<BillDayResponse>> GetBillDaysAsync(int billId, CancellationToken ct) => repository.GetBillDaysAsync(billId, ct);
    public Task<PageResponse<AlertResponse>> GetAlertsAsync(int page, int pageSize, int? zoneId, MDMS.Domain.AlertStatus? status, CancellationToken ct) => repository.GetAlertsAsync(page, pageSize, zoneId, status, ct);
    public Task<PageResponse<NotificationResponse>> GetNotificationsAsync(int page, int pageSize, int? customerId, bool? isRead, CancellationToken ct) => repository.GetNotificationsAsync(page, pageSize, customerId, isRead, ct);
    public Task<PageResponse<AuditLogResponse>> GetAuditLogsAsync(int page, int pageSize, string? entityType, CancellationToken ct) => repository.GetAuditLogsAsync(page, pageSize, entityType, ct);
    public Task<IReadOnlyList<SettingResponse>> GetSettingsAsync(CancellationToken ct) => repository.GetSettingsAsync(ct);
    public Task<ZoneSettingResponse?> GetZoneSettingsAsync(int zoneId, CancellationToken ct) => repository.GetZoneSettingsAsync(zoneId, ct);
    public Task<EnterpriseSettingResponse?> GetEnterpriseSettingsAsync(CancellationToken ct) => repository.GetEnterpriseSettingsAsync(ct);
    public Task<PageResponse<PreferenceResponse>> GetPreferencesAsync(int page, int pageSize, int? customerId, CancellationToken ct) => repository.GetPreferencesAsync(page, pageSize, customerId, ct);
    public Task<AdminDashboardResponse> GetAdminDashboardAsync(CancellationToken ct) => repository.GetAdminDashboardAsync(ct);
    public Task<ZoneDashboardResponse?> GetZoneDashboardAsync(int zoneId, CancellationToken ct) => repository.GetZoneDashboardAsync(zoneId, ct);
    public Task<CustomerDashboardResponse?> GetCustomerDashboardAsync(int customerId, CancellationToken ct) => repository.GetCustomerDashboardAsync(customerId, ct);
}
