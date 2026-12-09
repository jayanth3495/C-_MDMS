using MDMS.Domain;
using System.ComponentModel.DataAnnotations;

namespace MDMS.Application;

public sealed class BillingOptions
{
    public const string SectionName = "Billing";
    public decimal TariffPerKwh { get; set; } = 8.25m;
}

public sealed record BillingCalculation(
    decimal OpeningReading,
    decimal ClosingReading,
    decimal ConsumptionKwh,
    decimal TariffPerKwh,
    decimal Amount);

public static class FixedRateBillCalculator
{
    public static BillingCalculation Calculate(
        decimal? openingReading,
        decimal? closingReading,
        decimal tariffPerKwh)
    {
        if (openingReading is null)
            throw new InvalidOperationException("An opening meter reading is not available for this period.");
        if (closingReading is null)
            throw new InvalidOperationException("A closing meter reading is not available for this period.");

        return Calculate(openingReading.Value, closingReading.Value, tariffPerKwh);
    }

    public static BillingCalculation Calculate(
        decimal openingReading,
        decimal closingReading,
        decimal tariffPerKwh)
    {
        if (tariffPerKwh <= 0)
            throw new ArgumentOutOfRangeException(nameof(tariffPerKwh), "Tariff must be positive.");
        if (openingReading < 0 || closingReading < 0)
            throw new ArgumentOutOfRangeException(nameof(openingReading), "Meter readings cannot be negative.");
        if (closingReading < openingReading)
            throw new ArgumentException("Closing reading cannot be lower than opening reading.");

        if (openingReading > 999999999999.99m || closingReading > 999999999999.99m)
            throw new ArgumentOutOfRangeException(nameof(closingReading), "Meter reading exceeds the supported range.");
        if (tariffPerKwh > 99999999.9999m)
            throw new ArgumentOutOfRangeException(nameof(tariffPerKwh), "Tariff exceeds the supported range.");

        var consumption = decimal.Round(closingReading - openingReading, 2, MidpointRounding.AwayFromZero);
        var amount = decimal.Round(consumption * tariffPerKwh, 2, MidpointRounding.AwayFromZero);
        if (consumption > 9999999999.99m || amount > 9999999999.99m)
            throw new ArgumentOutOfRangeException(nameof(closingReading), "Bill total exceeds the supported range.");
        return new BillingCalculation(openingReading, closingReading, consumption, tariffPerKwh, amount);
    }
}

public sealed record GenerateBillRequest(
    [param: Range(1, int.MaxValue)] int MeterId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd);

public sealed record GeneratedBillResponse(
    int Id,
    int CustomerId,
    int MeterId,
    string MeterNumber,
    string BillNumber,
    DateTimeOffset PeriodStart,
    DateTimeOffset PeriodEnd,
    decimal OpeningReading,
    decimal ClosingReading,
    decimal ConsumptionKwh,
    decimal TariffPerKwh,
    decimal Amount,
    BillStatus Status,
    DateTimeOffset GeneratedAt);

public interface IBillingService
{
    Task<ServiceResult<GeneratedBillResponse>> GenerateBillAsync(
        int meterId,
        DateOnly periodStart,
        DateOnly periodEnd,
        int? zoneScopeId,
        CancellationToken cancellationToken);
}
