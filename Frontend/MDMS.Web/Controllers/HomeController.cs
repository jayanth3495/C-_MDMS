using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using MDMS.Web.Models;

namespace MDMS.Web.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        if (!(User.Identity?.IsAuthenticated ?? false)) return Redirect("/login");
        if (User.IsInRole("Enterprise Admin")) return Redirect("/enterprise/dashboard");
        if (User.IsInRole("Zone Admin")) return Redirect("/zone/dashboard");
        return Redirect("/user/dashboard");
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
