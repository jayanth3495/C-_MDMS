using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels;
using System.Security.Claims;

namespace MDMS.Web.Controllers;

public sealed class AccountController(MdmsApiClient api) : Controller
{
    [AllowAnonymous, HttpGet("/login")]
    public IActionResult Login(string? returnUrl = null) => View(new LoginViewModel());

    [AllowAnonymous, HttpPost("/login"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(model);

        var result = await api.PostJsonAsync<SignInApiResponse>("/api/auth/login",
            new { model.Email, model.Password }, cancellationToken);
        if (result is null || string.IsNullOrWhiteSpace(result.AccessToken))
        {
            ModelState.AddModelError(string.Empty, "The email or password is incorrect, or the service is unavailable.");
            return View(model);
        }

        HttpContext.Session.SetString("mdms_access_token", result.AccessToken);
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, result.User.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new("sub", result.User.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, result.User.FullName),
            new(ClaimTypes.Email, result.User.Email),
            new("name", result.User.FullName),
            new(ClaimTypes.Role, result.User.Role),
            new("role", result.User.Role)
        };
        if (result.User.ZoneId is int zoneId) claims.Add(new Claim("zone_id", zoneId.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        if (result.User.CustomerId is int customerId) claims.Add(new Claim("customer_id", customerId.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        if (result.User.MustChangePassword) claims.Add(new Claim("must_change_password", "true"));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
            new AuthenticationProperties { IsPersistent = model.RememberMe, ExpiresUtc = result.ExpiresAt });

        if (result.User.MustChangePassword)
            return RedirectToAction(nameof(ChangePassword));

        if (Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl!);
        return result.User.Role switch
        {
            "Enterprise Admin" => Redirect("/enterprise/dashboard"),
            "Zone Admin" => Redirect("/zone/dashboard"),
            _ => Redirect("/user/dashboard")
        };
    }

    [Authorize, HttpPost("/logout"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        HttpContext.Session.Clear();
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous, HttpGet("/forgot-password")] public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());
    [AllowAnonymous, HttpPost("/forgot-password"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        if (!await api.PostStatusAsync("/api/auth/forgot-password", new { model.Email }, ct))
        {
            ModelState.AddModelError(string.Empty, "Password reset email is currently unavailable. Please try again later.");
            return View(model);
        }
        return RedirectToAction(nameof(CheckEmail));
    }
    [AllowAnonymous, HttpGet("/check-email")] public IActionResult CheckEmail() => View();
    [AllowAnonymous, HttpGet("/reset-password")] public IActionResult ResetPassword(string? email, string? token) =>
        View(new ResetPasswordViewModel { Email = email ?? string.Empty, Token = token ?? string.Empty });
    [AllowAnonymous, HttpPost("/reset-password"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        if (model.NewPassword != model.ConfirmPassword)
        {
            ModelState.AddModelError(nameof(model.ConfirmPassword), "The passwords do not match.");
            return View(model);
        }
        if (!await api.PostStatusAsync("/api/auth/reset-password", new { model.Email, model.Token, model.NewPassword }, ct))
        {
            ModelState.AddModelError(string.Empty, "The reset link is invalid or expired, or the password does not meet policy.");
            return View(model);
        }
        return RedirectToAction(nameof(PasswordUpdated));
    }
    [AllowAnonymous, HttpGet("/account/setup")] public IActionResult SetupAccount(int? userId, string? token) =>
        View(new AccountSetupViewModel { UserId = userId ?? 0, Token = token ?? string.Empty });
    [AllowAnonymous, HttpPost("/account/setup"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SetupAccount(AccountSetupViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        if (model.NewPassword != model.ConfirmPassword)
        {
            ModelState.AddModelError(nameof(model.ConfirmPassword), "The passwords do not match.");
            return View(model);
        }
        if (!await api.PostStatusAsync("/api/auth/setup-account", new { model.UserId, model.Token, model.NewPassword }, ct))
        {
            ModelState.AddModelError(string.Empty, "The setup link is invalid or expired, or the password does not meet policy.");
            return View(model);
        }
        return RedirectToAction(nameof(PasswordUpdated));
    }
    [Authorize, HttpGet("/change-password")]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [Authorize, HttpPost("/change-password"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        if (model.NewPassword != model.ConfirmPassword)
        {
            ModelState.AddModelError(nameof(model.ConfirmPassword), "The passwords do not match.");
            return View(model);
        }
        if (!await api.PostStatusAsync("/api/auth/change-password", new { model.CurrentPassword, model.NewPassword }, ct))
        {
            ModelState.AddModelError(string.Empty, "The current password is incorrect or the new password does not meet policy.");
            return View(model);
        }
        HttpContext.Session.Clear();
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(PasswordUpdated));
    }

    [AllowAnonymous, HttpGet("/password-updated")] public IActionResult PasswordUpdated() => View();

    public sealed record SignInApiResponse(string AccessToken, DateTimeOffset ExpiresAt, SignInUser User);
    public sealed record SignInUser(int Id, string FullName, string Role, int? ZoneId, int? CustomerId, string Email, bool MustChangePassword = false);
}
