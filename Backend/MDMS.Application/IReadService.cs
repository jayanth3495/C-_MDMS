namespace MDMS.Application;

/// <summary>Read-only application queries used by the API.</summary>
public interface IReadService
{
    Task<PageResponse<ZoneResponse>> GetZonesAsync(int page, int pageSize, CancellationToken ct, string? search = null, bool? isActive = null, string? sortBy = null, bool sortDescending = false);
    Task<ZoneResponse?> GetZoneAsync(int id, CancellationToken ct);
    Task<PageResponse<CustomerResponse>> GetCustomersAsync(int page, int pageSize, int? zoneId, string? search, CancellationToken ct, bool? isActive = null, string? sortBy = null, bool sortDescending = false);
    Task<CustomerResponse?> GetCustomerAsync(int id, CancellationToken ct);
    Task<PageResponse<MeterResponse>> GetMetersAsync(int page, int pageSize, int? customerId, int? zoneId, CancellationToken ct, string? search = null, MDMS.Domain.MeterStatus? status = null, string? sortBy = null, bool sortDescending = false);
    Task<MeterResponse?> GetMeterAsync(int id, CancellationToken ct);
    Task<PageResponse<MeterReadingResponse>> GetReadingsAsync(int page, int pageSize, int? meterId, int? customerId, CancellationToken ct, DateTimeOffset? fromUtc = null, DateTimeOffset? toExclusiveUtc = null);
    Task<PageResponse<BillResponse>> GetBillsAsync(int page, int pageSize, int? customerId, int? zoneId, MDMS.Domain.BillStatus? status, CancellationToken ct, string? search = null, int? month = null, int? year = null, string? sortBy = null, bool sortDescending = false);
    Task<BillResponse?> GetBillAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<BillDayResponse>> GetBillDaysAsync(int billId, CancellationToken ct);
    Task<PageResponse<AlertResponse>> GetAlertsAsync(int page, int pageSize, int? zoneId, MDMS.Domain.AlertStatus? status, CancellationToken ct, MDMS.Domain.AlertSeverity? severity = null, int? meterId = null, string? search = null, DateTimeOffset? from = null, DateTimeOffset? to = null, string? sortBy = null, bool sortDescending = false, int? customerId = null, MDMS.Domain.AlertType? type = null);
    Task<PageResponse<NotificationResponse>> GetNotificationsAsync(int page, int pageSize, int? customerId, int? zoneId, bool? isRead, CancellationToken ct, string? search = null, string? sortBy = null, bool sortDescending = true);
    Task<UnifiedNotificationsResponse> GetUnifiedNotificationsAsync(int customerId, int page, int pageSize, CancellationToken ct, string? type = null, bool? isRead = null, string? search = null, string? sortBy = null, bool sortDescending = true);
    Task<PageResponse<AuditLogResponse>> GetAuditLogsAsync(int page, int pageSize, string? entityType, CancellationToken ct, string? actor = null, string? action = null, DateTimeOffset? from = null, DateTimeOffset? to = null, string? sortBy = null, bool sortDescending = false, string? search = null);
    Task<IReadOnlyList<SettingResponse>> GetSettingsAsync(CancellationToken ct);
    Task<ZoneSettingResponse?> GetZoneSettingsAsync(int zoneId, CancellationToken ct);
    Task<EnterpriseSettingResponse?> GetEnterpriseSettingsAsync(CancellationToken ct);
    Task<PageResponse<PreferenceResponse>> GetPreferencesAsync(int page, int pageSize, int? customerId, CancellationToken ct);
    Task<AdminDashboardResponse> GetAdminDashboardAsync(CancellationToken ct);
    Task<ZoneDashboardResponse?> GetZoneDashboardAsync(int zoneId, CancellationToken ct);
    Task<CustomerDashboardResponse?> GetCustomerDashboardAsync(int customerId, CancellationToken ct);
}

/// <summary>Persistence query contract implemented by the infrastructure layer.</summary>
public interface IReadRepository : IReadService
{
}
