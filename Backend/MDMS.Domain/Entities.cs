
namespace MDMS.Domain;

public enum MeterStatus { Active, Inactive, Faulty }
public enum BillStatus { Paid, Pending, Unpaid, Overdue }
public enum AlertSeverity { Low, Medium, High, Critical }
public enum AlertStatus { Open, Acknowledged, Resolved }
public enum AlertType { General, HighConsumption }
public enum NotificationType { Bill, Alert, System }
public enum ImportRowStatus { Invalid, Imported, Failed }
public enum MeterCommandType { PingMeter, RequestLatestReading }
public enum MeterCommandStatus { Pending, Queued, Processing, Succeeded, Failed }

// Phase 3 - Dummy Payment Management
public enum PaymentMethod
{
    UPI,
    Card,
    NetBanking
}

public enum PaymentStatus
{
    Succeeded,
    Failed
}

public sealed class Zone
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Code { get; set; }
    public required string Region { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<Customer> Customers { get; set; } = [];
    public ICollection<ZoneAdmin> Admins { get; set; } = [];
}

public sealed class ZoneAdmin
{
    public int Id { get; set; }
    public int ZoneId { get; set; }
    public required string FullName { get; set; }
    public required string Email { get; set; }
    public required string EmployeeNumber { get; set; }
    public Zone? Zone { get; set; }
}

public sealed class Customer
{
    public int Id { get; set; }
    public int ZoneId { get; set; }
    public required string CustomerNumber { get; set; }
    public required string FullName { get; set; }
    public required string Email { get; set; }
    public required string Phone { get; set; }
    public required string Address { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public bool IsActive { get; set; } = true;
    public Zone? Zone { get; set; }
    public ICollection<Meter> Meters { get; set; } = [];
    public ICollection<Bill> Bills { get; set; } = [];
    public ICollection<CustomerPreference> Preferences { get; set; } = [];
    public ICollection<Notification> Notifications { get; set; } = [];
}

public sealed class Meter
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public int ZoneId { get; set; }
    public required string SerialNumber { get; set; }
    public required string MeterType { get; set; }
    public MeterStatus Status { get; set; }
    public DateTimeOffset InstalledAt { get; set; }
    public Customer? Customer { get; set; }
    public Zone? Zone { get; set; }
    public ICollection<MeterReading> Readings { get; set; } = [];
    public ICollection<Bill> Bills { get; set; } = [];
    public ICollection<BulkMeterCommand> BulkCommands { get; set; } = [];
}

public sealed class MeterReading
{
    public int Id { get; set; }
    public int MeterId { get; set; }
    public DateTimeOffset ReadAt { get; set; }
    public decimal ConsumptionKwh { get; set; }
    public decimal CumulativeKwh { get; set; }
    public Meter? Meter { get; set; }
}

public sealed class Bill
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public int? MeterId { get; set; }
    public required string BillNumber { get; set; }
    public DateTimeOffset PeriodStart { get; set; }
    public DateTimeOffset PeriodEnd { get; set; }
    public DateTimeOffset IssuedAt { get; set; }
    public DateTimeOffset DueAt { get; set; }
    public decimal ConsumptionKwh { get; set; }
    public decimal Amount { get; set; }
    public decimal? OpeningReading { get; set; }
    public decimal? ClosingReading { get; set; }
    public decimal? TariffPerKwh { get; set; }
    public BillStatus Status { get; set; }
    public Customer? Customer { get; set; }
    public Meter? Meter { get; set; }
    public ICollection<BillDay> BillDays { get; set; } = [];

    // Phase 3 - Payment transactions for this bill
    public ICollection<PaymentTransaction> PaymentTransactions { get; set; } = [];
}

public sealed class PaymentTransaction
{
    public int Id { get; set; }

    public int BillId { get; set; }

    public required string ReferenceNumber { get; set; }

    public decimal Amount { get; set; }

    public PaymentMethod Method { get; set; }

    public PaymentStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Bill? Bill { get; set; }
}

public sealed class BillDay
{
    public int Id { get; set; }
    public int BillId { get; set; }
    public DateTimeOffset Date { get; set; }
    public decimal ReadingKwh { get; set; }
    public decimal ConsumptionKwh { get; set; }
    public decimal Cost { get; set; }
    public Bill? Bill { get; set; }
}

public sealed class Alert
{
    public int Id { get; set; }
    public int? MeterId { get; set; }
    public int? ZoneId { get; set; }
    public AlertType Type { get; set; } = AlertType.General;
    public decimal? ConsumptionKwh { get; set; }
    public decimal? ThresholdKwh { get; set; }
    // Calendar-day period used by the admin high-consumption evaluation (HighConsumptionAlertService).
    public DateOnly? PeriodStart { get; set; }
    public DateOnly? PeriodEnd { get; set; }
    // Exact-timestamp window used by the zone Phase 3 evaluation (Phase3Service).
    public DateTimeOffset? EvaluationStart { get; set; }
    public DateTimeOffset? EvaluationEnd { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public AlertSeverity Severity { get; set; }
    public AlertStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Meter? Meter { get; set; }
    public Zone? Zone { get; set; }
}

public sealed class Notification
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public required string Title { get; set; }
    public required string Message { get; set; }
    public NotificationType Type { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public bool IsRead { get; set; }
    public Customer? Customer { get; set; }
}

public sealed class AuditLog
{
    public int Id { get; set; }
    public required string Actor { get; set; }
    public required string Action { get; set; }
    public required string EntityType { get; set; }
    public required string EntityId { get; set; }
    public required string Details { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}

public sealed class SystemSetting
{
    public int Id { get; set; }
    public required string Key { get; set; }
    public required string Value { get; set; }
    public required string Description { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class CustomerPreference
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public required string Key { get; set; }
    public required string Value { get; set; }
    public Customer? Customer { get; set; }
}

public sealed class ZoneSetting
{
    public int Id { get; set; }
    public int ZoneId { get; set; }
    public decimal HighConsumptionThreshold { get; set; }
    public decimal LowConsumptionThreshold { get; set; }
    public int AbnormalReadingFrequencyDays { get; set; }
    public int InactiveMeterDurationDays { get; set; }
    public bool EmailNotificationsEnabled { get; set; }
    public bool SmsNotificationsEnabled { get; set; }
    public Zone? Zone { get; set; }
}

public sealed class EnterpriseSetting
{
    public int Id { get; set; }
    public int DataRetentionDays { get; set; }
    public int AutoLogoutMinutes { get; set; }
    public int AuditLogRetentionDays { get; set; }
    public required string TimeZone { get; set; }
    public required string DefaultLanguage { get; set; }
    public required string Currency { get; set; }
    public bool EmailNotificationsEnabled { get; set; }
    public bool SmsNotificationsEnabled { get; set; }
}

public sealed class ImportJob
{
    public int Id { get; set; }
    public int ZoneId { get; set; }
    public required string Actor { get; set; }
    public required string FileName { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public int TotalRows { get; set; }
    public int ImportedCount { get; set; }
    public int FailedCount { get; set; }
    public Zone? Zone { get; set; }
    public ICollection<ImportRow> Rows { get; set; } = [];
}

public sealed class ImportRow
{
    public int Id { get; set; }
    public int ImportJobId { get; set; }
    public int RowNumber { get; set; }
    public int? CustomerId { get; set; }
    public int? MeterId { get; set; }
    public ImportRowStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
    public ImportJob? ImportJob { get; set; }
}

public sealed class BulkCommandRequest
{
    public Guid Id { get; set; }
    public int ZoneId { get; set; }
    public int RequestedByUserId { get; set; }
    public MeterCommandType CommandType { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public Zone? Zone { get; set; }
    public ICollection<BulkMeterCommand> Commands { get; set; } = [];
}

public sealed class BulkMeterCommand
{
    public Guid Id { get; set; }
    public Guid RequestId { get; set; }
    public int MeterId { get; set; }
    public MeterCommandStatus Status { get; set; }
    public string? Result { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public int AttemptCount { get; set; }
    public BulkCommandRequest? Request { get; set; }
    public Meter? Meter { get; set; }
}
