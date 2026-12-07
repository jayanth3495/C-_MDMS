using MDMS.Web.Services.ApiClient;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

[Authorize]
public sealed class NotificationActionsController(MdmsApiClient api) : Controller
{
    [HttpPost("/notifications/{id:int}/read"), ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(int id, string? returnUrl, CancellationToken ct)
    {
        await api.PatchStatusAsync($"/api/notifications/{id}/read", new { isRead = true }, ct);
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction("Index", "Home");
    }

    [HttpPost("/notifications/mark-all"), ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAll(string? returnUrl, CancellationToken ct)
    {
        await api.PostStatusAsync("/api/notifications/read-all", new { }, ct);
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction("Index", "Home");
    }
}
