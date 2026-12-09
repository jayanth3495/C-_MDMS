using System.Text.Json;

namespace MDMS.Web.ViewModels;

public sealed class BillingGenerationViewModel
{
    public IReadOnlyList<BillingMeterOptionViewModel> Meters { get; set; } = [];
    public int MeterId { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public string? Message { get; set; }
    public string? ErrorMessage { get; set; }
    public GeneratedBillSummaryViewModel? GeneratedBill { get; set; }

    public static IReadOnlyList<BillingMeterOptionViewModel> ReadMeters(JsonElement? response)
    {
        if (response is not { ValueKind: JsonValueKind.Object } json ||
            !TryGetProperty(json, "items", out var items) || items.ValueKind != JsonValueKind.Array)
            return [];

        return items.EnumerateArray()
            .Select(item =>
            {
                TryGetProperty(item, "id", out var id);
                TryGetProperty(item, "serialNumber", out var serialNumber);
                TryGetProperty(item, "customerName", out var customerName);
                return new BillingMeterOptionViewModel(
                    id.ValueKind == JsonValueKind.Number ? id.GetInt32() : 0,
                    serialNumber.ValueKind == JsonValueKind.String ? serialNumber.GetString() ?? "" : "",
                    customerName.ValueKind == JsonValueKind.String ? customerName.GetString() ?? "" : "");
            })
            .Where(meter => meter.Id > 0)
            .ToArray();
    }

    public static int? ReadTotalCount(JsonElement? response)
    {
        if (response is not { ValueKind: JsonValueKind.Object } json ||
            !TryGetProperty(json, "totalCount", out var count) ||
            count.ValueKind != JsonValueKind.Number || !count.TryGetInt32(out var result))
            return null;
        return result;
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

public sealed record BillingMeterOptionViewModel(int Id, string SerialNumber, string CustomerName);

public sealed record GeneratedBillSummaryViewModel(
    int Id,
    string BillNumber,
    string MeterNumber,
    DateTimeOffset PeriodStart,
    DateTimeOffset PeriodEnd,
    decimal OpeningReading,
    decimal ClosingReading,
    decimal ConsumptionKwh,
    decimal TariffPerKwh,
    decimal Amount,
    string Status,
    DateTimeOffset GeneratedAt);
