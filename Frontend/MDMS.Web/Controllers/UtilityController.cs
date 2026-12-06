using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

public sealed class UtilityController : Controller
{
    [Route("/maintenance")] public IActionResult Maintenance() => View();
    [Route("/access-denied")] public IActionResult AccessDenied() => View();
    [Route("/404")] public IActionResult NotFoundPage() => View();
    [Route("/500")] public IActionResult ServerError() => View();
}
