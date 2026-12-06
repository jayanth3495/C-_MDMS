using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels;

namespace MDMS.Web.Controllers;

public sealed class UserController(MdmsApiClient api) : Controller
{
    [Route("/user/dashboard")]
    public Task<IActionResult> Dashboard(CancellationToken ct) => Page("Dashboard", "Customer consumption and billing overview", "/api/dashboard/end-user", "end-user", ct);
    [Route("/user/bills")]
    public Task<IActionResult> Bills(CancellationToken ct) => Page("Bills & Payments", "Billing history and payment preview", "/api/bills", "end-user", ct);
    [Route("/user/bills/{id:long}")]
    public async Task<IActionResult> BillDetails(long id, CancellationToken ct) =>
        await PageResult("Bill Details", $"Bill {id}", $"/api/bills/{id}", "end-user", ct);
    [Route("/user/meters")]
    public Task<IActionResult> MeterData(CancellationToken ct) => Page("Meter Data", "Usage readings and trends", "/api/meters", "end-user", ct);
    [Route("/user/alerts")]
    public Task<IActionResult> Alerts(CancellationToken ct) => Page("Alerts & Notifications", "Customer notifications", "/api/notifications", "end-user", ct);
    [Route("/user/profile")]
    public IActionResult Profile()
    {
        ViewData["Role"] = "end-user";
        return View("ProfileSettings", new PageViewModel
        {
            Title = "Profile & Settings",
            Subtitle = "Profile, security and notification preferences"
        });
    }
    
    private async Task<IActionResult> Page(string title, string subtitle, string path, string role, CancellationToken ct) =>
        await PageResult(title, subtitle, path, role, ct);

    private async Task<IActionResult> PageResult(string title, string subtitle, string path, string role, CancellationToken ct)
    {
        var data = await api.GetAsync(path, ct);
        ViewData["Role"] = role;
        return View("ContentPage", new PageViewModel
        {
            Title = title,
            Subtitle = subtitle,
            ApiPath = path,
            Data = data,
            ErrorMessage = data is null ? "The Backend API is unavailable or returned no data." : null
        });
    }
}

public sealed class ZoneController(MdmsApiClient api) : Controller
{
    private const string ZonesApiPath = "/api/zones?page=1&pageSize=100";

    [Route("/zone/dashboard")]
    public Task<IActionResult> Dashboard(int? zoneId, CancellationToken ct) =>
        ApiPage("Dashboard", "Zone overview", "/api/dashboard/zone", zoneId, ct);

    [Route("/zone/meters")]
    public Task<IActionResult> Meters(int? zoneId, CancellationToken ct) =>
        ApiPage("Meter Management", "Meters in the selected zone", "/api/meters", zoneId, ct);

    [Route("/zone/meters/{id}")]
    public Task<IActionResult> MeterDetails(int id, int? zoneId, CancellationToken ct) =>
        ApiPage("Meter Details", $"Meter {id}", $"/api/meters/{id}", zoneId, ct);

    [Route("/zone/users")]
    public Task<IActionResult> Users(int? zoneId, CancellationToken ct) =>
        ApiPage("User Management", "Customers in the selected zone", "/api/customers", zoneId, ct);

    [Route("/zone/reports")]
    public Task<IActionResult> Reports(int? zoneId, CancellationToken ct) =>
        ApiPage("Reports & Analytics", "Zone consumption analysis", "/api/dashboard/zone", zoneId, ct);

    [Route("/zone/alerts")]
    public Task<IActionResult> Alerts(int? zoneId, CancellationToken ct) =>
        ApiPage("Alerts", "Zone alert activity", "/api/alerts", zoneId, ct);

    [Route("/zone/settings")]
    public Task<IActionResult> Settings(int? zoneId, CancellationToken ct) =>
        ApiPage("Settings", "Zone thresholds and notification channels", "/api/settings/zone", zoneId, ct);

    private async Task<IActionResult> ApiPage(string title, string subtitle, string path, int? zoneId, CancellationToken ct)
    {
        var zonesResponse = await api.GetAsync(ZonesApiPath, ct);
        var zones = ParseZones(zonesResponse);
        var selectedZone = zoneId.HasValue ? zones.FirstOrDefault(zone => zone.Id == zoneId.Value) : null;
        var zoneUnavailable = zonesResponse is null;
        JsonElement? data = null;
        string? errorMessage = zoneUnavailable ? "Could not load zones from the Backend API." : null;

        if (zoneId.HasValue && selectedZone is null && !zoneUnavailable)
            errorMessage = "The selected zone is not available. Choose a zone from the selector.";
        else if (selectedZone is not null)
        {
            var zoneScopedPath = $"{path}{(path.Contains('?') ? "&" : "?")}zoneId={selectedZone.Id}";
            if (path.StartsWith("/api/meters/", StringComparison.Ordinal))
            {
                var meters = await api.GetAsync($"/api/meters?zoneId={selectedZone.Id}&page=1&pageSize=100", ct);
                var meterId = int.Parse(path["/api/meters/".Length..], System.Globalization.CultureInfo.InvariantCulture);
                if (!ContainsRecordId(meters, meterId))
                    errorMessage = "That meter does not belong to the selected zone.";
                else
                    data = await api.GetAsync(path, ct);
            }
            else
            {
                data = await api.GetAsync(zoneScopedPath, ct);
            }

            if (data is null && errorMessage is null)
                errorMessage = "The selected zone data could not be loaded from the Backend API.";
        }

        ViewData["Role"] = "zone";
        ViewData["SelectedZoneId"] = selectedZone?.Id;
        return View("~/Views/Shared/ContentPage.cshtml", new PageViewModel
        {
            Title = title,
            Subtitle = subtitle,
            ApiPath = selectedZone is null ? null : $"{path}?zoneId={selectedZone.Id}",
            Data = data,
            ErrorMessage = errorMessage,
            Zones = zones,
            SelectedZoneId = selectedZone?.Id,
            ZoneSelectionRequired = selectedZone is null && errorMessage is null
        });
    }

    private static IReadOnlyList<ZoneOptionViewModel> ParseZones(JsonElement? response)
    {
        if (response is not { ValueKind: JsonValueKind.Object } value ||
            !TryGetProperty(value, "items", out var items) ||
            items.ValueKind != JsonValueKind.Array)
            return [];

        return items.EnumerateArray()
            .Where(item => TryGetProperty(item, "id", out _) && TryGetProperty(item, "name", out _))
            .Select(item =>
            {
                TryGetProperty(item, "id", out var id);
                TryGetProperty(item, "name", out var name);
                return new ZoneOptionViewModel(id.GetInt32(), name.GetString() ?? string.Empty);
            })
            .ToArray();
    }

    private static bool TryGetProperty(JsonElement element, string propertyName, out JsonElement value)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static bool ContainsRecordId(JsonElement? response, int id)
    {
        if (response is not { ValueKind: JsonValueKind.Object } value ||
            !TryGetProperty(value, "items", out var items) ||
            items.ValueKind != JsonValueKind.Array)
            return false;

        return items.EnumerateArray().Any(item =>
            TryGetProperty(item, "id", out var recordId) &&
            recordId.ValueKind == JsonValueKind.Number &&
            recordId.GetInt32() == id);
    }
}

public sealed class EnterpriseController(MdmsApiClient api) : Controller
{
    [Route("/enterprise/dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct) => await ApiPage("Dashboard", "Organisation-wide overview", "/api/dashboard/enterprise", ct);
    [Route("/enterprise/zones")]
    public async Task<IActionResult> Zones(CancellationToken ct) => await ApiPage("Zone Management", "Organisation zones", "/api/zones", ct);
    [Route("/enterprise/zones/{id}")]
    public async Task<IActionResult> ZoneDetails(string id, CancellationToken ct) => await ApiPage("Zone Details", $"Zone {id}", $"/api/zones/{Uri.EscapeDataString(id)}", ct);
    [Route("/enterprise/meters")]
    public async Task<IActionResult> Meters(CancellationToken ct) => await ApiPage("Meter Management", "Meters across all zones", "/api/meters", ct);
    [Route("/enterprise/users")]
    public async Task<IActionResult> Users(CancellationToken ct) => await ApiPage("User & Role Management", "Administrators and consumers", "/api/customers", ct);
    [Route("/enterprise/reports")]
    public async Task<IActionResult> Reports(CancellationToken ct) => await ApiPage("Reports & Analytics", "Cross-zone consumption comparison", "/api/dashboard/enterprise", ct);
    [Route("/enterprise/alerts")]
    public async Task<IActionResult> Alerts(CancellationToken ct) => await ApiPage("Alerts", "Organisation alerts", "/api/alerts", ct);
    [Route("/enterprise/audit")]
    public async Task<IActionResult> Audit(CancellationToken ct) => await ApiPage("Audit Logs", "Recorded system activity", "/api/audit-logs", ct);
    [Route("/enterprise/settings")]
    public async Task<IActionResult> Settings(CancellationToken ct) => await ApiPage("Settings & Configuration", "Enterprise policies", "/api/settings/enterprise", ct);

    private async Task<IActionResult> ApiPage(string title, string subtitle, string path, CancellationToken ct)
    {
        var data = await api.GetAsync(path, ct);
        ViewData["Role"] = "enterprise";
        return View("~/Views/Shared/ContentPage.cshtml", new PageViewModel
        {
            Title = title, Subtitle = subtitle, ApiPath = path, Data = data,
            ErrorMessage = data is null ? "The Backend API is unavailable or returned no data." : null
        });
    }
}
