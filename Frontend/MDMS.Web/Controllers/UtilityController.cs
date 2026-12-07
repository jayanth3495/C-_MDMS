using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace MDMS.Web.Controllers;

public sealed class UtilityController : Controller
{
    [AllowAnonymous, Route("/maintenance")] public IActionResult Maintenance() => View();
    [AllowAnonymous, Route("/access-denied")] public IActionResult AccessDenied() => View();
    [AllowAnonymous, Route("/404")] public IActionResult NotFoundPage() => View();
    [AllowAnonymous, Route("/500")] public IActionResult ServerError() => View();
}
