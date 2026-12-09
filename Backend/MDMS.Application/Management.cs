using System.ComponentModel.DataAnnotations;

namespace MDMS.Application;

public sealed record ServiceResult<T>(T? Value, string? Error = null, bool NotFound = false, bool Conflict = false, bool Forbidden = false)
{
    public bool Succeeded => Error is null && !NotFound;
}

public sealed record ZoneWriteRequest(
    [Required, StringLength(120, MinimumLength = 2)] string Name,
    [Required, StringLength(20, MinimumLength = 2)] string Code,
    [Required, StringLength(120, MinimumLength = 2)] string Region,
    [Range(-90, 90)] decimal? Latitude,
    [Range(-180, 180)] decimal? Longitude);

public sealed record CustomerWriteRequest(
    [Required, StringLength(30, MinimumLength = 2)] string CustomerNumber,
    [Required, StringLength(160, MinimumLength = 2)] string FullName,
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(30)] string Phone,
    [Required, StringLength(300)] string Address,
    [Range(1, int.MaxValue)] int ZoneId);

public sealed record ZoneAdminWriteRequest(
    [Required, StringLength(160, MinimumLength = 2)] string FullName,
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(30)] string EmployeeNumber,
    [Range(1, int.MaxValue)] int ZoneId);

public sealed record MeterWriteRequest(
    [Range(1, int.MaxValue)] int CustomerId,
    [Required, StringLength(40, MinimumLength = 2)] string SerialNumber,
    [Required, StringLength(40, MinimumLength = 2)] string MeterType,
    MDMS.Domain.MeterStatus Status,
    DateTimeOffset InstalledAt);

public sealed record ProvisionedCustomer(CustomerResponse Customer, int UserId);
public sealed record ProvisionedZoneAdmin(int ZoneAdminId, int UserId, string FullName, string Email, string EmployeeNumber, int ZoneId);
public sealed record UserUpdateRequest([Required, StringLength(160, MinimumLength = 2)] string FullName);
public sealed record ProfileWriteRequest([Required, StringLength(160, MinimumLength = 2)] string FullName,
    [StringLength(30), RegularExpression(ProfileValidation.PhonePattern, ErrorMessage = ProfileValidation.PhoneMessage)] string? Phone,
    [StringLength(300)] string? Address);
/// <summary>Shared profile input rules for the API and the web front end.</summary>
public static class ProfileValidation
{
    /// <summary>Optional leading +, then 7–20 digits, spaces, hyphens or parentheses.</summary>
    public const string PhonePattern = @"^\+?[0-9 ()\-]{7,20}$";
    public const string PhoneMessage = "Enter a valid phone number (digits, spaces, hyphens or brackets, optionally starting with +).";
}
public sealed record NotificationPreferencesWriteRequest(bool EmailNotificationsEnabled, bool SmsNotificationsEnabled);
public sealed record ZoneSettingsWriteRequest([Range(typeof(decimal), "0", "999999")] decimal HighConsumptionThreshold,
    [Range(typeof(decimal), "0", "999999")] decimal LowConsumptionThreshold,
    [Range(1, 365)] int AbnormalReadingFrequencyDays, [Range(1, 365)] int InactiveMeterDurationDays,
    bool EmailNotificationsEnabled, bool SmsNotificationsEnabled);
public sealed record EnterpriseSettingsWriteRequest([Range(1, 3650)] int DataRetentionDays,
    [Range(1, 1440)] int AutoLogoutMinutes, [Range(1, 3650)] int AuditLogRetentionDays,
    [Required, StringLength(100)] string TimeZone, [Required, StringLength(30)] string DefaultLanguage,
    [Required, StringLength(10)] string Currency, bool EmailNotificationsEnabled, bool SmsNotificationsEnabled);
public sealed record ProfileResponse(UserResponse User, string? Phone, string? Address,
    bool EmailNotificationsEnabled, bool SmsNotificationsEnabled);
public sealed record ImportRowOutcome(int RowNumber, int? CustomerId, MDMS.Domain.ImportRowStatus Status, string? ErrorMessage, int? MeterId = null);

public interface IManagementService
{
    Task<ServiceResult<ZoneResponse>> CreateZoneAsync(ZoneWriteRequest request, string actor, CancellationToken ct);
    Task<ServiceResult<ZoneResponse>> UpdateZoneAsync(int id, ZoneWriteRequest request, string actor, CancellationToken ct);
    Task<ServiceResult<ZoneResponse>> SetZoneActiveAsync(int id, bool isActive, string actor, CancellationToken ct);
    Task<ServiceResult<int>> GetZoneDeactivationImpactAsync(int id, CancellationToken ct);
    Task<ServiceResult<ProvisionedZoneAdmin>> CreateZoneAdminAsync(ZoneAdminWriteRequest request, string actor, CancellationToken ct);
    Task<ServiceResult<ProvisionedCustomer>> CreateCustomerAsync(CustomerWriteRequest request, string actor, CancellationToken ct);
    Task<ServiceResult<CustomerResponse>> UpdateCustomerAsync(int id, CustomerWriteRequest request, string actor, CancellationToken ct);
    Task<ServiceResult<CustomerResponse>> SetCustomerActiveAsync(int id, bool isActive, string actor, CancellationToken ct);
    Task<ServiceResult<MeterResponse>> CreateMeterAsync(MeterWriteRequest request, string actor, CancellationToken ct);
    Task<ServiceResult<MeterResponse>> UpdateMeterAsync(int id, MeterWriteRequest request, string actor, CancellationToken ct);
    Task<ServiceResult<MeterResponse>> SetMeterStatusAsync(int id, MDMS.Domain.MeterStatus status, string actor, CancellationToken ct);
    Task<ServiceResult<bool>> SetNotificationReadAsync(int id, bool isRead, int? customerId, int? zoneId, CancellationToken ct);
    Task<int> SetAllNotificationsReadAsync(int? customerId, int? zoneId, CancellationToken ct);
    Task<PageResponse<UserResponse>> GetUsersAsync(int page, int pageSize, string? search, string? role, bool? isActive, int? zoneId, CancellationToken ct, string? sortBy = null, bool sortDescending = false);
    Task<ServiceResult<UserResponse>> GetUserAsync(int id, CancellationToken ct);
    Task<ServiceResult<UserResponse>> UpdateUserAsync(int id, UserUpdateRequest request, string actor, int? zoneScopeId, CancellationToken ct);
    Task<ServiceResult<UserResponse>> SetUserActiveAsync(int id, bool isActive, string actor, int? zoneScopeId, bool enterpriseAdmin, CancellationToken ct);
    Task<ServiceResult<ProfileResponse>> GetProfileAsync(int id, CancellationToken ct);
    Task<ServiceResult<ProfileResponse>> UpdateProfileAsync(int id, ProfileWriteRequest request, string actor, CancellationToken ct);
    Task<ServiceResult<ProfileResponse>> UpdateNotificationPreferencesAsync(int id, NotificationPreferencesWriteRequest request, CancellationToken ct);
    Task<ServiceResult<ZoneSettingResponse>> UpdateZoneSettingsAsync(int zoneId, ZoneSettingsWriteRequest request, string actor, CancellationToken ct);
    Task<ServiceResult<EnterpriseSettingResponse>> UpdateEnterpriseSettingsAsync(EnterpriseSettingsWriteRequest request, string actor, CancellationToken ct);
    Task<ServiceResult<bool>> ValidateImportedCustomerAsync(CustomerWriteRequest request, CancellationToken ct);
    Task<int> RecordCustomerImportAsync(int zoneId, string actor, string fileName, IReadOnlyList<ImportRowOutcome> rows, CancellationToken ct);
    Task<ServiceResult<int>> ValidateImportedMeterAsync(int zoneId, string customerNumber, MeterWriteRequest request, CancellationToken ct);
    Task<int> RecordMeterImportAsync(int zoneId, string actor, string fileName, IReadOnlyList<ImportRowOutcome> rows, CancellationToken ct);
}
