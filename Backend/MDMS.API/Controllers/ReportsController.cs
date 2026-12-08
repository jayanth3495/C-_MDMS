using System.Globalization;
using System.Text;
using MDMS.Application;
using MDMS.Domain;
using MDMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MDMS.API.Controllers;

[Route("api/reports")]
public sealed class ReportsController : ApiControllerBase
{
    private readonly IReadService _service;
    private readonly IReportingService _reports;

    public ReportsController(IReadService service, IReportingService reports) : base(service)
    {
        _service = service;
        _reports = reports;
    }

    [HttpGet("consumption")]
    [Authorize(Roles = MdmsRoles.All)]
    public async Task<ActionResult<ConsumptionReportResponse>> Consumption([FromQuery] string period = "month",
        DateOnly? startDate = null, DateOnly? endDate = null, int? meterId = null, int? zoneId = null, CancellationToken ct = default)
    {
        var result = await BuildConsumptionAsync(period, startDate, endDate, meterId, zoneId, ct);
        return result.NotFound ? NotFound() : result.Forbidden ? Forbid() : result.Error is not null
            ? BadRequest(new ProblemDetails { Title = result.Error }) : Ok(result.Value);
    }

    [HttpGet("map")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin)]
    public async Task<ActionResult<IReadOnlyList<ZoneMapResponse>>> Map(CancellationToken ct) => Ok(await _reports.GetEnterpriseMapAsync(ct));

    [HttpGet("audit-logs.csv")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin)]
    public async Task<IActionResult> AuditLogExport(int pageSize = 100, string? entityType = null, string? actor = null,
        string? action = null, DateTimeOffset? from = null, DateTimeOffset? to = null, string? sortBy = null, bool sortDescending = true, string? search = null, CancellationToken ct = default)
    {
        if (from.HasValue && to.HasValue && to < from) return BadRequest(new ProblemDetails { Title = "The date range is invalid." });
        var rows = new List<AuditLogResponse>();
        const int maximumRows = 50_000;
        var size = Math.Clamp(pageSize, 1, 500);
        var first = await _service.GetAuditLogsAsync(1, size, entityType, ct, actor, action, from, to, sortBy, sortDescending, search);
        rows.AddRange(first.Items);
        for (var page = 2; rows.Count < Math.Min(first.TotalCount, maximumRows); page++)
        {
            var next = await _service.GetAuditLogsAsync(page, size, entityType, ct, actor, action, from, to, sortBy, sortDescending, search);
            if (next.Items.Count == 0) break;
            rows.AddRange(next.Items);
        }
        return Csv("audit-logs.csv", ["Id", "Actor", "Action", "EntityType", "EntityId", "Details", "OccurredAt"],
            rows.Select(x => new object?[] { x.Id, x.Actor, x.Action, x.EntityType, x.EntityId, x.Details, x.OccurredAt }));
    }

    [HttpGet("consumption.pdf")]
    [Authorize(Roles = MdmsRoles.All)]
    public async Task<IActionResult> ConsumptionPdf(string period = "month", DateOnly? startDate = null,
        DateOnly? endDate = null, int? meterId = null, int? zoneId = null, CancellationToken ct = default)
    {
        var result = await BuildConsumptionAsync(period, startDate, endDate, meterId, zoneId, ct);
        if (result.NotFound) return NotFound();
        if (result.Forbidden) return Forbid();
        if (result.Error is not null || result.Value is null) return BadRequest(new ProblemDetails { Title = result.Error });
        var report = result.Value;
        QuestPDF.Settings.License = LicenseType.Community;
        var pdf = Document.Create(document => document.Page(page =>
        {
            page.Margin(36);
            page.Header().Column(header =>
            {
                header.Item().Text("MDMS Consumption Report").FontSize(21).SemiBold().FontColor(Colors.Blue.Darken2);
                header.Item().Text($"Period: {report.Period} · {report.StartDate:yyyy-MM-dd} to {report.EndDate:yyyy-MM-dd}").FontSize(10);
                header.Item().Text($"Generated: {DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm} UTC").FontSize(9).FontColor(Colors.Grey.Darken1);
                if (report.ZoneId.HasValue) header.Item().Text($"Zone: {report.ZoneId}");
                if (report.MeterId.HasValue) header.Item().Text($"Meter: {report.MeterId}");
            });
            page.Content().PaddingVertical(16).Table(table =>
            {
                table.ColumnsDefinition(columns => { columns.RelativeColumn(); columns.RelativeColumn(); columns.RelativeColumn(); });
                table.Header(header =>
                {
                    header.Cell().Background(Colors.Grey.Lighten3).Padding(6).Text("Bucket").SemiBold();
                    header.Cell().Background(Colors.Grey.Lighten3).Padding(6).Text("Consumption (kWh)").SemiBold();
                    header.Cell().Background(Colors.Grey.Lighten3).Padding(6).Text("Readings").SemiBold();
                });
                foreach (var bucket in report.Buckets)
                {
                    table.Cell().Padding(6).Text(bucket.Label);
                    table.Cell().Padding(6).Text(bucket.ConsumptionKwh.ToString("N2", CultureInfo.InvariantCulture));
                    table.Cell().Padding(6).Text(bucket.ReadingCount.ToString(CultureInfo.InvariantCulture));
                }
            });
            page.Footer().AlignRight().Text("MDMS · Phase 2").FontSize(9).FontColor(Colors.Grey.Darken1);
        })).GeneratePdf();
        return File(pdf, "application/pdf", "mdms-consumption-report.pdf");
    }
    [HttpGet("export/customers.csv")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
    public async Task<IActionResult> Customers(int? zoneId = null, string? search = null, bool? isActive = null, string? sortBy = null, bool sortDescending = false, CancellationToken ct = default)
    {
        if (IsZoneAdmin && zoneId is null) zoneId = ZoneScopeId;
        var rows = await ReadAll((page, size) => _service.GetCustomersAsync(page, size, zoneId, search, ct, isActive, sortBy, sortDescending), ct);
        return Csv("customers.csv", ["Id", "ZoneId", "Zone", "CustomerNumber", "Name", "Email", "Phone", "Address", "Active"],
            rows.Select(x => new object?[] { x.Id, x.ZoneId, x.ZoneName, x.CustomerNumber, x.FullName, x.Email, x.Phone, x.Address, x.IsActive }));
    }

    [HttpGet("export/meters.csv")]
    [Authorize(Roles = MdmsRoles.All)]
    public async Task<IActionResult> Meters(int? zoneId = null, string? search = null, MeterStatus? status = null, string? sortBy = null, bool sortDescending = false, CancellationToken ct = default)
    {
        if (IsZoneAdmin && zoneId is null) zoneId = ZoneScopeId;
        var customerId = IsEndUser ? CustomerScopeId : null;
        if (IsEndUser && customerId is null) return Forbid();
        var rows = await ReadAll((page, size) => _service.GetMetersAsync(page, size, customerId, zoneId, ct, search, status, sortBy, sortDescending), ct);
        return Csv("meters.csv", ["Id", "CustomerId", "Customer", "ZoneId", "Zone", "SerialNumber", "MeterType", "Status", "InstalledAt"],
            rows.Select(x => new object?[] { x.Id, x.CustomerId, x.CustomerName, x.ZoneId, x.ZoneName, x.SerialNumber, x.MeterType, x.Status, x.InstalledAt }));
    }

    [HttpGet("export/bills.csv")]
    [Authorize(Roles = MdmsRoles.All)]
    public async Task<IActionResult> Bills(int? zoneId = null, BillStatus? status = null, string? search = null, int? month = null, int? year = null, string? sortBy = null, bool sortDescending = false, CancellationToken ct = default)
    {
        if (IsZoneAdmin && zoneId is null) zoneId = ZoneScopeId;
        var customerId = IsEndUser ? CustomerScopeId : null;
        if (IsEndUser && customerId is null) return Forbid();
        if (month is < 1 or > 12 || year is < 2000 or > 2200) return BadRequest(new ProblemDetails { Title = "Bill month or year is invalid." });
        var rows = await ReadAll((page, size) => _service.GetBillsAsync(page, size, customerId, zoneId, status, ct, search, month, year, sortBy, sortDescending), ct);
        return Csv("bills.csv", ["Id", "CustomerId", "Customer", "BillNumber", "PeriodStart", "PeriodEnd", "IssuedAt", "DueAt", "ConsumptionKwh", "Amount", "Status"],
            rows.Select(x => new object?[] { x.Id, x.CustomerId, x.CustomerName, x.BillNumber, x.PeriodStart, x.PeriodEnd, x.IssuedAt, x.DueAt, x.ConsumptionKwh, x.Amount, x.Status }));
    }

    [HttpGet("summary.pdf")]
    [Authorize(Roles = MdmsRoles.All)]
    public async Task<IActionResult> SummaryPdf(int? zoneId = null, CancellationToken ct = default)
    {
        var title = "MDMS summary report";
        var lines = new List<string> { $"Generated: {DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm} UTC", $"Role: {User.FindFirst("role")?.Value ?? "Unknown"}" };
        if (IsEnterpriseAdmin)
        {
            var dashboard = await _service.GetAdminDashboardAsync(ct);
            lines.AddRange([$"Zones: {dashboard.ZoneCount}", $"Customers: {dashboard.CustomerCount}", $"Meters: {dashboard.MeterCount}", $"Active meters: {dashboard.ActiveMeterCount}", $"Open alerts: {dashboard.OpenAlertCount}", $"Overdue bills: {dashboard.OverdueBillCount}", $"Outstanding amount: {dashboard.OutstandingAmount.ToString("N2", CultureInfo.InvariantCulture)}"]);
        }
        else if (IsZoneAdmin && (zoneId ?? ZoneScopeId) is int selectedZoneId)
        {
            var dashboard = await _service.GetZoneDashboardAsync(selectedZoneId, ct);
            if (dashboard is null) return Forbid();
            lines.AddRange([$"Zone: {dashboard.ZoneName}", $"Customers: {dashboard.CustomerCount}", $"Meters: {dashboard.MeterCount}", $"Active meters: {dashboard.ActiveMeterCount}", $"Open alerts: {dashboard.OpenAlertCount}", $"Unpaid bills: {dashboard.UnpaidBillCount}", $"Outstanding amount: {dashboard.OutstandingAmount.ToString("N2", CultureInfo.InvariantCulture)}"]);
        }
        else if (IsEndUser && CustomerScopeId is int customerId)
        {
            var dashboard = await _service.GetCustomerDashboardAsync(customerId, ct);
            if (dashboard is null) return Forbid();
            lines.AddRange([$"Customer: {dashboard.CustomerName}", $"Meters: {dashboard.MeterCount}", $"Latest consumption: {dashboard.LatestConsumptionKwh.ToString("N2", CultureInfo.InvariantCulture)} kWh", $"Unpaid bills: {dashboard.UnpaidBillCount}", $"Outstanding amount: {dashboard.OutstandingAmount.ToString("N2", CultureInfo.InvariantCulture)}", $"Unread notifications: {dashboard.UnreadNotificationCount}"]);
        }
        else return Forbid();

        QuestPDF.Settings.License = LicenseType.Community;
        var pdf = Document.Create(document => document.Page(page =>
        {
            page.Margin(40);
            page.Header().Text(title).FontSize(22).SemiBold().FontColor(Colors.Blue.Darken2);
            page.Content().PaddingVertical(20).Column(column =>
            {
                foreach (var line in lines) column.Item().PaddingBottom(8).Text(line).FontSize(12);
            });
            page.Footer().AlignRight().Text("MDMS · Phase 2").FontSize(9).FontColor(Colors.Grey.Darken1);
        })).GeneratePdf();
        return File(pdf, "application/pdf", "mdms-summary.pdf");
    }

    private async Task<IReadOnlyList<T>> ReadAll<T>(Func<int, int, Task<PageResponse<T>>> load, CancellationToken ct)
    {
        const int pageSize = 100;
        const int maximumRows = 50_000;
        var first = await load(1, pageSize);
        var rows = new List<T>(first.Items);
        for (var page = 2; rows.Count < Math.Min(first.TotalCount, maximumRows); page++)
        {
            ct.ThrowIfCancellationRequested();
            var next = await load(page, pageSize);
            if (next.Items.Count == 0) break;
            rows.AddRange(next.Items);
        }
        return rows;
    }

    private FileContentResult Csv(string fileName, IReadOnlyList<string> headers, IEnumerable<object?[]> rows)
    {
        var csv = new StringBuilder();
        csv.AppendLine(string.Join(',', headers.Select(EscapeCsv)));
        foreach (var row in rows)
            csv.AppendLine(string.Join(',', row.Select(value => EscapeCsv(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty))));
        return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray(), "text/csv; charset=utf-8", fileName);
    }

    private static string EscapeCsv(string value)
    {
        var safe = value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + value : value;
        return '"' + safe.Replace("\"", "\"\"", StringComparison.Ordinal) + '"';
    }

    private static bool ValidRange(string period, DateOnly start, DateOnly end)
    {
        if (end < start) return false;
        return period switch
        {
            "day" => start == end,
            "week" => end == start.AddDays(6),
            "month" => start.Day == 1 && start.Year == end.Year && start.Month == end.Month && end.Day == DateTime.DaysInMonth(end.Year, end.Month),
            "year" => start.Month == 1 && start.Day == 1 && end.Month == 12 && end.Day == 31 && start.Year == end.Year,
            _ => false
        };
    }

    private async Task<ServiceResult<ConsumptionReportResponse>> BuildConsumptionAsync(string period, DateOnly? startDate,
        DateOnly? endDate, int? meterId, int? zoneId, CancellationToken ct)
    {
        var normalized = period.Trim().ToLowerInvariant();
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5).AddMinutes(30));
        var start = startDate ?? (normalized switch
        {
            "day" => today,
            "week" => today.AddDays(-6),
            "year" => new DateOnly(today.Year, 1, 1),
            _ => new DateOnly(today.Year, today.Month, 1)
        });
        var end = endDate ?? (normalized switch
        {
            "day" => start,
            "week" => start.AddDays(6),
            "year" => new DateOnly(start.Year, 12, 31),
            _ => new DateOnly(start.Year, start.Month, DateTime.DaysInMonth(start.Year, start.Month))
        });
        if (!ValidRange(normalized, start, end)) return new(null, "Date range does not match the requested day, week, month or year period.");
        int? customerId = null;
        if (IsZoneAdmin && zoneId is null) zoneId = ZoneScopeId;
        else if (IsEndUser)
        {
            if (CustomerScopeId is not int scope) return new(null, Forbidden: true);
            customerId = scope;
            zoneId = null;
        }
        if (meterId.HasValue)
        {
            var meter = await _service.GetMeterAsync(meterId.Value, ct);
            if (meter is null) return new(null, NotFound: true);
            if (IsEndUser && meter.CustomerId != customerId || IsZoneAdmin && zoneId.HasValue && meter.ZoneId != zoneId) return new(null, NotFound: true);
        }
        return new(await _reports.GetConsumptionAsync(normalized, start, end, zoneId, customerId, meterId, ct));
    }
}
