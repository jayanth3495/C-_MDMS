using System.Text.Json;
using MDMS.Web.Services.ApiClient;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

[Authorize]
public sealed class ManagementActionsController(MdmsApiClient api) : Controller
{
    [HttpPost("/management/zone-admins"), Authorize(Roles = "Enterprise Admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateZoneAdmin(int zoneId, string fullName, string email, string employeeNumber, CancellationToken ct)
    {
        if (zoneId < 1 || string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(employeeNumber))
            TempData["ZoneAdminProvisionMessage"] = "Enter a name, email address and employee number.";
        else
        {
            var result = await api.PostJsonAsync<JsonElement>($"/api/zones/{zoneId}/administrators",
                new { zoneId, fullName = fullName.Trim(), email = email.Trim(), employeeNumber = employeeNumber.Trim() }, ct);
            if (result is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty("setupEmailSent", out var sent) && sent.ValueKind == JsonValueKind.True)
                TempData["ZoneAdminProvisionMessage"] = "Zone Admin account created and account setup email sent.";
            else if (result is { ValueKind: JsonValueKind.Object })
                TempData["ZoneAdminProvisionMessage"] = "Zone Admin account created. Email delivery is not configured; configure SMTP to deliver the secure setup link.";
            else TempData["ZoneAdminProvisionMessage"] = "Zone Admin account could not be created. Check for duplicate email or employee number and confirm the API is available.";
        }
        return Redirect($"/enterprise/zones/{zoneId}");
    }

    [HttpPost("/management/{resource}/{operation}/{id?}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Write(string resource, string operation, int? id, [FromBody] JsonElement body, CancellationToken ct)
    {
        var enterprise = User.IsInRole("Enterprise Admin");
        var zone = User.IsInRole("Zone Admin");
        string? path = null;
        HttpMethod? method = null;
        int? zoneId = null;
        if (Request.Query.TryGetValue("zoneId", out var zoneValue) && int.TryParse(zoneValue, out var parsedZoneId)) zoneId = parsedZoneId;

        switch ((resource.ToLowerInvariant(), operation.ToLowerInvariant()))
        {
            case ("zones", "create") when enterprise:
                path = "/api/zones"; method = HttpMethod.Post; break;
            case ("zones", "update") when enterprise && id.HasValue:
                path = $"/api/zones/{id}"; method = HttpMethod.Put; break;
            case ("zones", "status") when enterprise && id.HasValue:
                path = $"/api/zones/{id}/status"; method = HttpMethod.Patch; break;
            case ("customers", "create") when zone:
                path = "/api/customers"; method = HttpMethod.Post; break;
            case ("customers", "update") when zone && id.HasValue:
                path = $"/api/customers/{id}"; method = HttpMethod.Put; break;
            case ("customers", "status") when zone && id.HasValue:
                path = $"/api/customers/{id}/status"; method = HttpMethod.Patch; break;
            case ("meters", "create") when enterprise || zone:
                path = "/api/meters"; method = HttpMethod.Post; break;
            case ("meters", "update") when (enterprise || zone) && id.HasValue:
                path = $"/api/meters/{id}"; method = HttpMethod.Put; break;
            case ("meters", "status") when (enterprise || zone) && id.HasValue:
                path = $"/api/meters/{id}/status"; method = HttpMethod.Patch; break;
            case ("users", "update") when (enterprise || zone) && id.HasValue:
                path = $"/api/users/{id}"; method = HttpMethod.Put; break;
            case ("users", "status") when (enterprise || zone) && id.HasValue:
                path = $"/api/users/{id}/status"; method = HttpMethod.Patch; break;
            case ("settings-enterprise", "update") when enterprise:
                path = "/api/settings/enterprise"; method = HttpMethod.Put; break;
            case ("settings-zone", "update") when enterprise || zone:
                var effectiveZoneId = zone ? null : zoneId;
                path = effectiveZoneId.HasValue ? $"/api/settings/zone?zoneId={effectiveZoneId.Value}" : "/api/settings/zone";
                method = HttpMethod.Put; break;
        }

        if (path is null || method is null) return Forbid();
        var result = await api.WriteJsonAsync(method, path, body, ct);
        return StatusCode(result.StatusCode, new { succeeded = result.Succeeded, error = result.Error, data = result.Body });
    }
}
