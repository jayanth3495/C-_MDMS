using System.Text.Json;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

[Authorize(Roles = "Enterprise Admin,Zone Admin")]
public sealed class BillingManagementController(MdmsApiClient api) : Controller
{
    [HttpGet("/admin/billing")]
    public Task<IActionResult> Index(CancellationToken cancellationToken) =>
        RenderPage(new BillingGenerationViewModel(), cancellationToken);

    [HttpGet("/admin/billing/bills/{id:int}")]
    public async Task<IActionResult> BillDetails(int id, CancellationToken cancellationToken)
    {
        JsonElement? bill = null;
        int? totalCount = null;
        var page = 1;
        while (page <= 1000 && (!totalCount.HasValue || (page - 1) * 100 < totalCount.Value))
        {
            var pageData = await api.GetAsync($"/api/bills?page={page}&pageSize=100", cancellationToken);
            if (pageData is not { ValueKind: JsonValueKind.Object } response ||
                !TryGetProperty(response, "items", out var items) || items.ValueKind != JsonValueKind.Array)
                break;

            totalCount = TryGetProperty(response, "totalCount", out var count) && count.TryGetInt32(out var total)
                ? total : (page - 1) * 100 + items.GetArrayLength();
            bill = items.EnumerateArray().FirstOrDefault(item =>
                TryGetProperty(item, "id", out var billId) && billId.TryGetInt32(out var value) && value == id);
            if (bill is { ValueKind: JsonValueKind.Object })
                break;

            page++;
        }

        if (bill is not { ValueKind: JsonValueKind.Object } billData)
            return NotFound();

        string ReadString(string name) => TryGetProperty(billData, name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty : string.Empty;
        int ReadInt(string name) => TryGetProperty(billData, name, out var value) && value.TryGetInt32(out var number)
            ? number : 0;
        decimal ReadDecimal(string name) => TryGetProperty(billData, name, out var value) && value.TryGetDecimal(out var number)
            ? number : 0m;
        decimal? ReadNullableDecimal(string name) => TryGetProperty(billData, name, out var value) &&
            value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number) ? number : null;
        DateTimeOffset ReadDate(string name) => TryGetProperty(billData, name, out var value) &&
            value.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(value.GetString(), out var date)
                ? date : DateTimeOffset.MinValue;

        ViewData["Role"] = User.IsInRole("Zone Admin") ? "zone" : "enterprise";
        return View("~/Views/User/BillDetails.cshtml", new UserBillDetailsViewModel
        {
            Id = id,
            CustomerId = ReadInt("customerId"),
            CustomerName = ReadString("customerName"),
            BillNumber = ReadString("billNumber"),
            PeriodStart = ReadDate("periodStart"),
            PeriodEnd = ReadDate("periodEnd"),
            IssuedAt = ReadDate("issuedAt"),
            DueAt = ReadDate("dueAt"),
            ConsumptionKwh = ReadDecimal("consumptionKwh"),
            Amount = ReadDecimal("amount"),
            Status = ReadString("status"),
            MeterNumber = string.IsNullOrWhiteSpace(ReadString("meterNumber")) ? null : ReadString("meterNumber"),
            OpeningReading = ReadNullableDecimal("openingReading"),
            ClosingReading = ReadNullableDecimal("closingReading"),
            TariffPerKwh = ReadNullableDecimal("tariffPerKwh"),
            IsAdminView = true
        });
    }

    [HttpPost("/admin/billing/generate"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Generate(
        BillingGenerationViewModel model,
        CancellationToken cancellationToken)
    {
        if (model.MeterId <= 0)
            ModelState.AddModelError(nameof(model.MeterId), "Select a meter.");
        if (model.PeriodStart == default || model.PeriodEnd == default || model.PeriodEnd <= model.PeriodStart)
            ModelState.AddModelError(nameof(model.PeriodEnd), "Enter a valid billing period.");

        if (!ModelState.IsValid)
        {
            model.ErrorMessage = "Select a meter and a valid billing period.";
            return await RenderPage(model, cancellationToken);
        }

        var request = JsonSerializer.SerializeToElement(new
        {
            meterId = model.MeterId,
            periodStart = model.PeriodStart,
            periodEnd = model.PeriodEnd
        });
        var result = await api.WriteJsonAsync(
            HttpMethod.Post,
            "/api/billing/generate",
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            model.ErrorMessage = result.Error ?? (result.StatusCode == 409
                ? "A bill already exists for this meter and billing period."
                : "The bill could not be generated. Check readings and try again.");
            return await RenderPage(model, cancellationToken);
        }

        if (result.Body is not { ValueKind: JsonValueKind.Object } body ||
            ReadGeneratedBill(body) is not { } generatedBill)
        {
            model.ErrorMessage = "The backend generated the bill, but its result could not be read. Refresh the bill history to confirm it.";
            return await RenderPage(model, cancellationToken);
        }

        TempData["GeneratedBill"] = body.GetRawText();
        return Redirect("/admin/billing");
    }

    private async Task<IActionResult> RenderPage(
        BillingGenerationViewModel model,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var previousMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(-1);
        if (model.PeriodStart == default)
            model.PeriodStart = previousMonth;
        if (model.PeriodEnd == default)
            model.PeriodEnd = new DateOnly(previousMonth.Year, previousMonth.Month,
                DateTime.DaysInMonth(previousMonth.Year, previousMonth.Month));

        var meters = new List<BillingMeterOptionViewModel>();
        int? totalCount = null;
        var page = 1;
        JsonElement? meterData = null;
        while (page <= 1000 && (!totalCount.HasValue || meters.Count < totalCount.Value))
        {
            meterData = await api.GetAsync($"/api/meters?page={page}&pageSize=100", cancellationToken);
            if (meterData is null)
                break;

            var batch = BillingGenerationViewModel.ReadMeters(meterData);
            if (batch.Count == 0)
            {
                totalCount ??= meters.Count;
                break;
            }

            meters.AddRange(batch);
            totalCount = BillingGenerationViewModel.ReadTotalCount(meterData) ?? meters.Count;
            page++;
        }

        model.Meters = meters;
        if (TempData["GeneratedBill"] is string generatedJson)
        {
            try
            {
                using var document = JsonDocument.Parse(generatedJson);
                model.GeneratedBill = ReadGeneratedBill(document.RootElement);
            }
            catch (JsonException)
            {
                model.ErrorMessage ??= "The generated bill summary could not be loaded.";
            }
        }
        if (meterData is null)
            model.ErrorMessage ??= "Meters could not be loaded from the Backend API.";

        ViewData["Role"] = User.IsInRole("Zone Admin") ? "zone" : "enterprise";
        return View("~/Views/Shared/BillingGeneration.cshtml", model);
    }

    private static GeneratedBillSummaryViewModel? ReadGeneratedBill(JsonElement body)
    {
        string ReadString(string name) => TryGetProperty(body, name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty : string.Empty;
        int ReadInt(string name) => TryGetProperty(body, name, out var value) && value.TryGetInt32(out var number)
            ? number : 0;
        decimal ReadDecimal(string name) => TryGetProperty(body, name, out var value) && value.TryGetDecimal(out var number)
            ? number : 0m;
        DateTimeOffset ReadDate(string name) => TryGetProperty(body, name, out var value) &&
            value.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(value.GetString(), out var date)
                ? date : DateTimeOffset.MinValue;

        if (body.ValueKind != JsonValueKind.Object || ReadInt("id") <= 0 || string.IsNullOrWhiteSpace(ReadString("billNumber")))
            return null;

        return new GeneratedBillSummaryViewModel(
            ReadInt("id"), ReadString("billNumber"), ReadString("meterNumber"),
            ReadDate("periodStart"), ReadDate("periodEnd"), ReadDecimal("openingReading"),
            ReadDecimal("closingReading"), ReadDecimal("consumptionKwh"),
            ReadDecimal("tariffPerKwh"), ReadDecimal("amount"), ReadString("status"),
            ReadDate("generatedAt"));
    }

    private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }
        value = default;
        return false;
    }
}
