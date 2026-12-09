using System.Text.Json;
using System.ComponentModel.DataAnnotations;

namespace MDMS.Web.ViewModels;

public sealed class PageViewModel
{
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string? ApiPath { get; set; }
    public JsonElement? Data { get; set; }
    public string? ErrorMessage { get; set; }
    public IReadOnlyList<ZoneOptionViewModel> Zones { get; set; } = [];
    public int? SelectedZoneId { get; set; }
    public bool ZoneSelectionRequired { get; set; }
    public bool EnableCustomerImport { get; set; }
    public bool EnableMeterImport { get; set; }
    public bool EnableZoneMap { get; set; }
    public bool EnableZoneAdminProvisioning { get; set; }
    public Guid? CustomerImportJobId { get; set; }
    public IReadOnlyList<string> CustomerImportErrors { get; set; } = [];
    public Guid? MeterImportJobId { get; set; }
    public IReadOnlyList<string> MeterImportErrors { get; set; } = [];
}

public sealed record ZoneOptionViewModel(int Id, string Name);

public sealed class LoginViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;
    public bool RememberMe { get; set; }
}

public sealed class ForgotPasswordViewModel
{
    [Required, EmailAddress] public string Email { get; set; } = string.Empty;
}

public sealed class ResetPasswordViewModel
{
    [Required, EmailAddress] public string Email { get; set; } = string.Empty;
    [Required] public string Token { get; set; } = string.Empty;
    [Required, MinLength(12), DataType(DataType.Password)] public string NewPassword { get; set; } = string.Empty;
    [Required, DataType(DataType.Password)] public string ConfirmPassword { get; set; } = string.Empty;
}

public sealed class AccountSetupViewModel
{
    [Range(1, int.MaxValue)] public int UserId { get; set; }
    [Required] public string Token { get; set; } = string.Empty;
    [Required, MinLength(12), DataType(DataType.Password)] public string NewPassword { get; set; } = string.Empty;
    [Required, DataType(DataType.Password)] public string ConfirmPassword { get; set; } = string.Empty;
}

public sealed class ProfileSettingsViewModel
{
    [Required, StringLength(160, MinimumLength = 2)] public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    // Same rule as the API's ProfileWriteRequest (MDMS.Application.ProfileValidation).
    [StringLength(30), RegularExpression(@"^\+?[0-9 ()\-]{7,20}$",
        ErrorMessage = "Enter a valid phone number (digits, spaces, hyphens or brackets, optionally starting with +).")]
    public string? Phone { get; set; }
    [StringLength(300)] public string? Address { get; set; }
    public bool EmailNotificationsEnabled { get; set; }
    public bool SmsNotificationsEnabled { get; set; }
    public string? Message { get; set; }
    public string? ErrorMessage { get; set; }
}

public sealed class NotificationPreferencesViewModel
{
    public bool EmailNotificationsEnabled { get; set; }
    public bool SmsNotificationsEnabled { get; set; }
}

public sealed class ChangePasswordViewModel
{
    [Required, DataType(DataType.Password)] public string CurrentPassword { get; set; } = string.Empty;
    [Required, MinLength(12), DataType(DataType.Password)] public string NewPassword { get; set; } = string.Empty;
    [Required, DataType(DataType.Password)] public string ConfirmPassword { get; set; } = string.Empty;
}

public sealed record NotificationBellItem(int Id, string Title, string Message, string CreatedAt);
public sealed record NotificationBellViewModel(int UnreadCount, IReadOnlyList<NotificationBellItem> Items, string ReturnUrl, string NotificationsUrl, bool IsUnavailable);
