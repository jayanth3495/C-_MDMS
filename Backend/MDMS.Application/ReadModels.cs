namespace MDMS.Application;

/// <summary>A page of results with its total count and requested page details.</summary>
public sealed record PageResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
/// <summary>Zone directory entry.</summary>
public sealed record ZoneResponse(int Id, string Name, string Code, string Region, int CustomerCount, decimal? Latitude, decimal? Longitude, bool IsActive);
/// <summary>Customer directory entry.</summary>
public sealed record CustomerResponse(int Id, int ZoneId, string ZoneName, string CustomerNumber, string FullName, string Email, string Phone, string Address, DateTimeOffset CreatedAt, bool IsActive);
/// <summary>Meter details.</summary>
public sealed record MeterResponse(int Id, int CustomerId, string CustomerName, int ZoneId, string ZoneName, string SerialNumber, string MeterType, MDMS.Domain.MeterStatus Status, DateTimeOffset InstalledAt);
/// <summary>Meter reading details.</summary>
public sealed record MeterReadingResponse(int Id, int MeterId, string MeterSerialNumber, DateTimeOffset ReadAt, decimal ConsumptionKwh, decimal CumulativeKwh);
/// <summary>Electricity bill details. Billing-generation fields are nullable for legacy bills.</summary>
public sealed record BillResponse(int Id, int CustomerId, string CustomerName, string BillNumber, DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd, DateTimeOffset IssuedAt, DateTimeOffset DueAt, decimal ConsumptionKwh, decimal Amount, MDMS.Domain.BillStatus Status)
{
    public int? MeterId { get; init; }
    public string? MeterNumber { get; init; }
    public decimal? OpeningReading { get; init; }
    public decimal? ClosingReading { get; init; }
    public decimal? TariffPerKwh { get; init; }
    public DateTimeOffset GeneratedAt { get; init; }
}
/// <summary>One daily reading and cost breakdown row for a bill.</summary>
public sealed record BillDayResponse(DateTimeOffset Date, decimal ReadingKwh, decimal ConsumptionKwh, decimal Cost);
/// <summary>Operational alert details.</summary>
public sealed record AlertResponse(int Id, int? MeterId, string? MeterSerialNumber, string Title, string Description, MDMS.Domain.AlertSeverity Severity, MDMS.Domain.AlertStatus Status, DateTimeOffset CreatedAt)
{
    public MDMS.Domain.AlertType Type { get; init; }
    public int? CustomerId { get; init; }
    public int? ZoneId { get; init; }
    public decimal? ConsumptionKwh { get; init; }
    public decimal? ThresholdKwh { get; init; }
    public DateOnly? PeriodStart { get; init; }
    public DateOnly? PeriodEnd { get; init; }
}
/// <summary>Customer notification details.</summary>
public sealed record NotificationResponse(int Id, int CustomerId, string Title, string Message, MDMS.Domain.NotificationType Type, DateTimeOffset CreatedAt, bool IsRead);
/// <summary>Aggregated counts across a customer's unified notifications and high-consumption alerts.</summary>
public sealed record UnifiedNotificationSummary(int TotalCount, int HighConsumptionAlertCount, int UnreadCount);
/// <summary>Unified End User notification or high-consumption alert entry.</summary>
public sealed record UnifiedNotificationItemResponse(
    string ItemKey,
    string SourceType,
    int SourceId,
    string Category,
    string Title,
    string Message,
    DateTimeOffset CreatedAt,
    bool IsRead,
    bool CanMarkAsRead,
    string? MeterNumber = null,
    decimal? ConsumptionKwh = null,
    decimal? ThresholdKwh = null,
    DateOnly? PeriodStart = null,
    DateOnly? PeriodEnd = null,
    MDMS.Domain.AlertStatus? AlertStatus = null,
    MDMS.Domain.AlertSeverity? AlertSeverity = null);
/// <summary>Paged unified End User notifications and high-consumption alerts with summary counts.</summary>
public sealed record UnifiedNotificationsResponse(
    IReadOnlyList<UnifiedNotificationItemResponse> Items,
    int Page,
    int PageSize,
    int TotalCount,
    UnifiedNotificationSummary Summary);
/// <summary>Audit log entry.</summary>
public sealed record AuditLogResponse(int Id, string Actor, string Action, string EntityType, string EntityId, string Details, DateTimeOffset OccurredAt);
/// <summary>System configuration setting.</summary>
public sealed record SettingResponse(string Key, string Value, string Description, DateTimeOffset UpdatedAt);
/// <summary>Zone-specific alert and notification thresholds.</summary>
public sealed record ZoneSettingResponse(int ZoneId, decimal HighConsumptionThreshold, decimal LowConsumptionThreshold, int AbnormalReadingFrequencyDays, int InactiveMeterDurationDays, bool EmailNotificationsEnabled, bool SmsNotificationsEnabled);
/// <summary>Organisation-wide configuration policies.</summary>
public sealed record EnterpriseSettingResponse(int DataRetentionDays, int AutoLogoutMinutes, int AuditLogRetentionDays, string TimeZone, string DefaultLanguage, string Currency, bool EmailNotificationsEnabled, bool SmsNotificationsEnabled);
/// <summary>Customer preference.</summary>
public sealed record PreferenceResponse(int CustomerId, string Key, string Value);
public sealed record UserResponse(int Id, string FullName, string Email, string Role, int? ZoneId, int? CustomerId, bool IsActive);
/// <summary>High-level counts and billing totals for an administrator dashboard.</summary>
public sealed record AdminDashboardResponse(int ZoneCount, int CustomerCount, int MeterCount, int ActiveMeterCount, int OpenAlertCount, int OverdueBillCount, decimal OutstandingAmount, IReadOnlyList<ZoneResponse> Zones);
/// <summary>Summary of a zone's customers, meters, bills, and alerts.</summary>
public sealed record ZoneDashboardResponse(int ZoneId, string ZoneName, int CustomerCount, int MeterCount, int ActiveMeterCount, int OpenAlertCount, int UnpaidBillCount, decimal OutstandingAmount);
/// <summary>Summary of a customer's meters, bills, and notifications.</summary>
public sealed record CustomerDashboardResponse(int CustomerId, string CustomerName, int MeterCount, decimal LatestConsumptionKwh, int UnpaidBillCount, decimal OutstandingAmount, int UnreadNotificationCount, IReadOnlyList<BillResponse> RecentBills)
{
    /// <summary>India calendar date of the customer's most recent reading on any meter; null when no readings exist.</summary>
    public DateOnly? LatestReadingDate { get; init; }
    /// <summary>Total consumption across all of the customer's meters on <see cref="LatestReadingDate"/>.</summary>
    public decimal? LatestDailyConsumptionKwh { get; init; }
}
public sealed record ConsumptionBucketResponse(string Label, decimal ConsumptionKwh, int ReadingCount);
public sealed record ConsumptionReportResponse(string Period, DateOnly StartDate, DateOnly EndDate, int? ZoneId, int? MeterId, IReadOnlyList<ConsumptionBucketResponse> Buckets);
public sealed record ZoneMapResponse(int Id, string Name, decimal? Latitude, decimal? Longitude, int CustomerCount, decimal MonthlyConsumptionKwh, int CriticalAlertCount);
