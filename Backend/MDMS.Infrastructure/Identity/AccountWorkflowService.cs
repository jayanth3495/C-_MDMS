using System.Text;
using System.Text.Encodings.Web;
using MDMS.Application;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;

namespace MDMS.Infrastructure.Identity;

public sealed class AccountWorkflowService(
    UserManager<ApplicationUser> users,
    IEmailService email) : IAccountWorkflowService
{
    public async Task<bool> SendPasswordResetAsync(string emailAddress, string frontendBaseUrl, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(emailAddress.Trim());
        if (user is null || !user.IsActive) return true;

        var token = await users.GeneratePasswordResetTokenAsync(user);
        var encodedToken = Encode(token);
        var link = $"{frontendBaseUrl.TrimEnd('/')}/reset-password?email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(encodedToken)}";
        await SendWorkflowEmail(user.Email!, "Reset your MDMS password", link, cancellationToken);
        return true;
    }

    public async Task<bool> ResetPasswordAsync(string emailAddress, string token, string newPassword)
    {
        var user = await users.FindByEmailAsync(emailAddress.Trim());
        if (user is null || !user.IsActive) return false;
        try
        {
            var result = await users.ResetPasswordAsync(user, Decode(token), newPassword);
            return result.Succeeded;
        }
        catch (FormatException) { return false; }
    }

    public async Task<bool> SendAccountSetupAsync(int userId, string frontendBaseUrl, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (user is null || !user.IsActive || user.EmailConfirmed || await users.HasPasswordAsync(user)) return false;

        var token = await users.GenerateUserTokenAsync(user, TokenOptions.DefaultProvider, "AccountSetup");
        var link = $"{frontendBaseUrl.TrimEnd('/')}/account/setup?userId={user.Id}&token={Uri.EscapeDataString(Encode(token))}";
        await SendWorkflowEmail(user.Email!, "Set up your MDMS account", link, cancellationToken);
        return true;
    }

    public async Task<bool> CompleteAccountSetupAsync(int userId, string token, string newPassword)
    {
        var user = await users.FindByIdAsync(userId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (user is null || !user.IsActive || user.EmailConfirmed || await users.HasPasswordAsync(user)) return false;

        string decodedToken;
        try { decodedToken = Decode(token); }
        catch (FormatException) { return false; }
        if (!await users.VerifyUserTokenAsync(user, TokenOptions.DefaultProvider, "AccountSetup", decodedToken)) return false;
        var added = await users.AddPasswordAsync(user, newPassword);
        if (!added.Succeeded) return false;
        user.EmailConfirmed = true;
        return (await users.UpdateAsync(user)).Succeeded;
    }

    public async Task<bool> ChangePasswordAsync(int userId, string currentPassword, string newPassword)
    {
        var user = await users.FindByIdAsync(userId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (user is null || !user.IsActive) return false;

        var claims = await users.GetClaimsAsync(user);
        var mustChangeClaims = claims
            .Where(c => string.Equals(c.Type, MdmsUserClaims.MustChangePassword, StringComparison.Ordinal))
            .ToList();
        if (mustChangeClaims.Count > 0 && string.Equals(currentPassword, newPassword, StringComparison.Ordinal))
            return false;

        var result = await users.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!result.Succeeded)
            return false;

        if (mustChangeClaims.Count > 0)
        {
            var removed = await users.RemoveClaimsAsync(user, mustChangeClaims);
            if (!removed.Succeeded)
                return false;
        }

        return true;
    }

    private async Task SendWorkflowEmail(string recipient, string subject, string link, CancellationToken cancellationToken)
    {
        if (!email.IsConfigured)
            throw new InvalidOperationException("SMTP settings are not configured.");
        var safeLink = HtmlEncoder.Default.Encode(link);
        var plainText = $"Use this secure, time-limited link to continue: {link}";
        var html = $"<p>Use this secure, time-limited link to continue:</p><p><a href=\"{safeLink}\">Continue to MDMS</a></p>";
        await email.SendAsync(recipient, subject, plainText, html, cancellationToken);
    }

    private static string Encode(string token) => Convert.ToBase64String(Encoding.UTF8.GetBytes(token))
        .TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string Decode(string token)
    {
        var base64 = token.Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '=');
        return Encoding.UTF8.GetString(Convert.FromBase64String(base64));
    }
}
