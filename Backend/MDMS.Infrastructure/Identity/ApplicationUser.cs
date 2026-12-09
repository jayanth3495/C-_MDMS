using Microsoft.AspNetCore.Identity;

namespace MDMS.Infrastructure.Identity;

public static class MdmsRoles
{
    public const string EnterpriseAdmin = "Enterprise Admin";
    public const string ZoneAdmin = "Zone Admin";
    public const string EndUser = "End-user";
    public const string All = EnterpriseAdmin + "," + ZoneAdmin + "," + EndUser;
}

public static class MdmsUserClaims
{
    public const string MustChangePassword = "must_change_password";
}

public sealed class ApplicationUser : IdentityUser<int>
{
    public required string FullName { get; set; }
    public bool IsActive { get; set; } = true;
    public int? ZoneId { get; set; }
    public int? CustomerId { get; set; }
    public bool EmailNotificationsEnabled { get; set; } = true;
    public bool SmsNotificationsEnabled { get; set; }
}
