using MDMS.Web.Services.ApiClient;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

[Authorize]
public sealed class ReportDownloadController(MdmsApiClient api) : Controller
{
    [HttpGet("/reports/export/{kind}")]
    public async Task<IActionResult> Export(string kind, CancellationToken ct, string? search = null, string? status = null,
        bool? isActive = null, int? month = null, int? year = null, string? sortBy = null, bool sortDescending = false,
        string? entityType = null, string? actor = null, string? action = null, DateTimeOffset? from = null, DateTimeOffset? to = null, string? searchAudit = null)
    {
        if (kind is not ("customers" or "meters" or "bills" or "audit")) return NotFound();
        var apiPath = kind == "audit" ? "/api/reports/audit-logs.csv" : $"/api/reports/export/{kind}.csv";
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(apiPath, new Dictionary<string, string?>
        {
            ["search"] = search,
            ["status"] = status,
            ["isActive"] = isActive?.ToString().ToLowerInvariant(),
            ["month"] = month?.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["year"] = year?.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["sortBy"] = sortBy,
            ["sortDescending"] = sortDescending.ToString().ToLowerInvariant(),
            ["entityType"] = entityType, ["actor"] = actor, ["action"] = action,
            ["from"] = from?.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
            ["to"] = to?.ToString("O", System.Globalization.CultureInfo.InvariantCulture)
            , ["search"] = searchAudit
        });
        var file = await api.GetFileAsync(query, ct);
        return file is null ? StatusCode(StatusCodes.Status503ServiceUnavailable, "The export is temporarily unavailable.") :
            File(file.Value.Content, file.Value.ContentType, $"mdms-{kind}.csv");
    }

    [HttpGet("/reports/summary.pdf")]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        var file = await api.GetFileAsync("/api/reports/summary.pdf", ct);
        return file is null ? StatusCode(StatusCodes.Status503ServiceUnavailable, "The report is temporarily unavailable.") :
            File(file.Value.Content, file.Value.ContentType, "mdms-summary.pdf");
    }

    [HttpGet("/reports/bills/{id:int}.pdf")]
    public async Task<IActionResult> Bill(int id, CancellationToken ct)
    {
        var file = await api.GetFileAsync($"/api/bills/{id}/pdf", ct);
        return file is null ? StatusCode(StatusCodes.Status404NotFound) :
            File(file.Value.Content, file.Value.ContentType, $"mdms-bill-{id}.pdf");
    }
}
