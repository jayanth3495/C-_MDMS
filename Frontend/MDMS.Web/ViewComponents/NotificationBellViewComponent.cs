using System.Text.Json;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.ViewComponents;

public sealed class NotificationBellViewComponent(MdmsApiClient api) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var role = HttpContext.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
        var notificationsUrl = role switch { "Zone Admin" => "/zone/notifications", "Enterprise Admin" => "/enterprise/notifications", _ => "/user/alerts" };
        var page = await api.GetAsync("/api/notifications?page=1&pageSize=5&isRead=false", HttpContext.RequestAborted);
        if (page is not { ValueKind: JsonValueKind.Object } value)
            return View(new NotificationBellViewModel(0, [], HttpContext.Request.Path + HttpContext.Request.QueryString, notificationsUrl, true));
        var unreadCount = value.TryGetProperty("totalCount", out var count) && count.TryGetInt32(out var countValue) ? countValue : 0;
        var items = new List<NotificationBellItem>();
        if (value.TryGetProperty("items", out var rows) && rows.ValueKind == JsonValueKind.Array)
        {
            foreach (var row in rows.EnumerateArray())
            {
                items.Add(new NotificationBellItem(
                    row.TryGetProperty("id", out var id) && id.TryGetInt32(out var idValue) ? idValue : 0,
                    ReadString(row, "title"),
                    StripDemoNotificationPrefix(ReadString(row, "message")),
                    ReadString(row, "createdAt")));
            }
        }
        return View(new NotificationBellViewModel(unreadCount, items,
            HttpContext.Request.Path + HttpContext.Request.QueryString, notificationsUrl, false));
    }

    private static string ReadString(JsonElement source, string property) =>
        source.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;

    private static string StripDemoNotificationPrefix(string message)
    {
        const string prefix = "Demo notification:";
        var trimmed = message.TrimStart();
        return trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? trimmed[prefix.Length..].TrimStart()
            : message;
    }
}
