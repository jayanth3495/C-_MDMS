using System.ComponentModel.DataAnnotations;
using MDMS.Domain;

namespace MDMS.Application;

public sealed class HighConsumptionAlertOptions
{
    public const string SectionName = "Alerts";
    public decimal HighConsumptionThresholdKwh { get; set; } = 200m;
}

public sealed record HighConsumptionCalculation(decimal? ConsumptionKwh, bool ExceedsThreshold);

public static class HighConsumptionCalculator
{
    public static HighConsumptionCalculation Calculate(
        decimal? openingReading,
        decimal? closingReading,
        decimal thresholdKwh)
    {
        if (thresholdKwh <= 0)
            throw new ArgumentOutOfRangeException(nameof(thresholdKwh), "The high-consumption threshold must be positive.");
        if (openingReading is null || closingReading is null)
            return new(null, false);
        if (openingReading < 0 || closingReading < openingReading)
            throw new ArgumentException("Meter readings are invalid for this period.");

        var consumption = decimal.Round(closingReading.Value - openingReading.Value, 2, MidpointRounding.AwayFromZero);
        return new(consumption, consumption > thresholdKwh);
    }
}

public sealed record EvaluateHighConsumptionRequest(
    [param: Range(1, int.MaxValue)] int MeterId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd);

public sealed record HighConsumptionEvaluationResponse(
    bool HasReadings,
    bool AlertCreated,
    bool AlreadyEvaluated,
    int? AlertId,
    int MeterId,
    string MeterNumber,
    int CustomerId,
    int ZoneId,
    decimal? ConsumptionKwh,
    decimal ThresholdKwh,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    AlertStatus? Status,
    DateTimeOffset? CreatedAt,
    string Message);

public interface IHighConsumptionAlertService
{
    Task<ServiceResult<HighConsumptionEvaluationResponse>> EvaluateAsync(
        EvaluateHighConsumptionRequest request,
        int? customerScopeId,
        int? zoneScopeId,
        CancellationToken cancellationToken);
}
