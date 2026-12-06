using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

public sealed class AccountController : Controller
{
    [Route("/login")] public IActionResult Login() => View();
    [Route("/forgot-password")] public IActionResult ForgotPassword() => View();
    [Route("/check-email")] public IActionResult CheckEmail() => View();
    [Route("/reset-password/{token}")] public IActionResult ResetPassword(string token) => View(model: token);
    [Route("/password-updated")] public IActionResult PasswordUpdated() => View();
}
