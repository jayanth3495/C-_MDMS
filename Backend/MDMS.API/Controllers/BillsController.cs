using MDMS.Application;
using MDMS.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using MDMS.Infrastructure.Identity;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Globalization;

namespace MDMS.API.Controllers;

/// <summary>Read endpoints for customer bills.</summary>
[Route("api/bills")]
public sealed class BillsController(IReadService service) : ApiControllerBase(service)
{
    /// <summary>Lists bills with optional customer, zone, and status filters.</summary>
    [HttpGet]
    [Authorize(Roles = MdmsRoles.All)]
    [ProducesResponseType(typeof(PageResponse<BillResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<BillResponse>>> GetAll(int page = 1, int pageSize = 25, int? customerId = null, int? zoneId = null, BillStatus? status = null, string? search = null, int? month = null, int? year = null, string? sortBy = null, bool sortDescending = false, CancellationToken cancellationToken = default)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);
        if (IsEndUser)
        {
            if (CustomerScopeId is not int customerScope) return Forbid();
            customerId = customerScope;
        }
        if (IsZoneAdmin && zoneId is null) zoneId = ZoneScopeId;
        if (IsZoneAdmin && ZoneScopeId is int scopedZone) zoneId = scopedZone;
        if (month is < 1 or > 12 || year is < 2000 or > 2200) return BadRequest(new ProblemDetails { Title = "Bill month or year is invalid." });
        return Ok(await ReadService.GetBillsAsync(page, pageSize, customerId, zoneId, status, cancellationToken, search, month, year, sortBy, sortDescending));
    }

    /// <summary>Gets one bill by identifier.</summary>
    [HttpGet("{id:int}")]
    [Authorize(Roles = MdmsRoles.All)]
    [ProducesResponseType(typeof(BillResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BillResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var result = await ReadService.GetBillAsync(id, cancellationToken);
        if (result is not null && !await CanAccessCustomerAsync(result.CustomerId, cancellationToken)) return Forbid();
        return result is null ? NotFound() : Ok(result);
    }

    /// <summary>Gets the daily consumption and cost breakdown for a bill.</summary>
    [HttpGet("{id:int}/days")]
    [Authorize(Roles = MdmsRoles.All)]
    [ProducesResponseType(typeof(IReadOnlyList<BillDayResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<BillDayResponse>>> GetDays(int id, CancellationToken cancellationToken)
    {
        var bill = await ReadService.GetBillAsync(id, cancellationToken);
        if (bill is null)
            return NotFound();
        if (!await CanAccessCustomerAsync(bill.CustomerId, cancellationToken)) return Forbid();
        return Ok(await ReadService.GetBillDaysAsync(id, cancellationToken));
    }

    [HttpGet("{id:int}/pdf")]
    [Authorize(Roles = MdmsRoles.All)]
    public async Task<IActionResult> GetPdf(int id, CancellationToken cancellationToken)
    {
        var bill = await ReadService.GetBillAsync(id, cancellationToken);
        if (bill is null || !await CanAccessCustomerAsync(bill.CustomerId, cancellationToken)) return NotFound();
        var days = await ReadService.GetBillDaysAsync(id, cancellationToken);
        QuestPDF.Settings.License = LicenseType.Community;
        var pdf = Document.Create(document => document.Page(page =>
        {
            page.Margin(36);
            page.Header().Column(header =>
            {
                header.Item().Text("MDMS Electricity Bill").FontSize(22).SemiBold().FontColor(Colors.Blue.Darken2);
                header.Item().Text($"Bill: {bill.BillNumber}").FontSize(14).SemiBold();
                header.Item().Text($"Customer: {bill.CustomerName} · ID {bill.CustomerId}");
                header.Item().Text($"Period: {bill.PeriodStart:yyyy-MM-dd} to {bill.PeriodEnd:yyyy-MM-dd}");
                header.Item().Text($"Issued: {bill.IssuedAt:yyyy-MM-dd} · Due: {bill.DueAt:yyyy-MM-dd}");
            });
            page.Content().PaddingVertical(18).Column(column =>
            {
                column.Item().Text($"Status: {bill.Status}    Consumption: {bill.ConsumptionKwh:N2} kWh    Amount: {bill.Amount.ToString("N2", CultureInfo.InvariantCulture)}").FontSize(13).SemiBold();
                column.Item().PaddingTop(12).Table(table =>
                {
                    table.ColumnsDefinition(columns => { columns.RelativeColumn(); columns.RelativeColumn(); columns.RelativeColumn(); columns.RelativeColumn(); });
                    table.Header(header =>
                    {
                        header.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text("Date").SemiBold();
                        header.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text("Reading kWh").SemiBold();
                        header.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text("Usage kWh").SemiBold();
                        header.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text("Cost").SemiBold();
                    });
                    foreach (var day in days)
                    {
                        table.Cell().Padding(5).Text(day.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                        table.Cell().Padding(5).Text(day.ReadingKwh.ToString("N2", CultureInfo.InvariantCulture));
                        table.Cell().Padding(5).Text(day.ConsumptionKwh.ToString("N2", CultureInfo.InvariantCulture));
                        table.Cell().Padding(5).Text(day.Cost.ToString("N2", CultureInfo.InvariantCulture));
                    }
                    if (days.Count == 0) table.Cell().ColumnSpan(4).Padding(8).Text("No stored daily breakdown is available for this bill.");
                });
            });
            page.Footer().AlignRight().Text($"Generated {DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm} UTC · MDMS").FontSize(9).FontColor(Colors.Grey.Darken1);
        })).GeneratePdf();
        return File(pdf, "application/pdf", $"{bill.BillNumber}.pdf");
    }

    private async Task<bool> CanAccessCustomerAsync(int customerId, CancellationToken cancellationToken)
    {
        if (IsEndUser) return CustomerScopeId == customerId;
        if (IsZoneAdmin)
        {
            var customer = await ReadService.GetCustomerAsync(customerId, cancellationToken);
            return customer is not null && customer.ZoneId == ZoneScopeId;
        }
        return IsEnterpriseAdmin;
    }
}
