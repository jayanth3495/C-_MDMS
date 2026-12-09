using System.Globalization;
using MDMS.Application;
using MDMS.Domain;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace MDMS.Infrastructure.Services;

internal sealed class HighConsumptionAlertService(
    ApplicationDbContext db,
    IOptions<HighConsumptionAlertOptions> options) : IHighConsumptionAlertService
{
    private const string DuplicateIndexName = "IX_Alerts_HighConsumption_Meter_Period";

    public async Task<ServiceResult<HighConsumptionEvaluationResponse>> EvaluateAsync(
        EvaluateHighConsumptionRequest request,
        int? customerScopeId,
        int? zoneScopeId,
        CancellationToken cancellationToken)
    {
        var threshold = options.Value.HighConsumptionThresholdKwh;
        if (threshold <= 0)
            return new(null, "The configured high-consumption threshold must be positive.");
        if (request.PeriodEnd <= request.PeriodStart || request.PeriodStart.Year < 2000 || request.PeriodEnd.Year > 2200)
            return new(null, "The selected consumption period is invalid.");

        var meterQuery = db.Meters.AsNoTracking().AsQueryable();
        if (customerScopeId.HasValue)
            meterQuery = meterQuery.Where(x => x.CustomerId == customerScopeId.Value);
        if (zoneScopeId.HasValue)
            meterQuery = meterQuery.Where(x => x.ZoneId == zoneScopeId.Value);

        var meter = await meterQuery.SingleOrDefaultAsync(x => x.Id == request.MeterId, cancellationToken);
        if (meter is null)
            return new(null, NotFound: true);

        var periodStart = UtcStartOfDay(request.PeriodStart);
        var periodEndExclusive = UtcStartOfDay(request.PeriodEnd.AddDays(1));
        var opening = await db.MeterReadings.AsNoTracking()
            .Where(x => x.MeterId == meter.Id && x.ReadAt <= periodStart)
            .OrderByDescending(x => x.ReadAt)
            .FirstOrDefaultAsync(cancellationToken);
        var closing = await db.MeterReadings.AsNoTracking()
            .Where(x => x.MeterId == meter.Id && x.ReadAt > periodStart && x.ReadAt < periodEndExclusive)
            .OrderByDescending(x => x.ReadAt)
            .FirstOrDefaultAsync(cancellationToken);

        HighConsumptionCalculation calculation;
        try
        {
            calculation = HighConsumptionCalculator.Calculate(
                opening?.CumulativeKwh,
                closing?.CumulativeKwh,
                threshold);
        }
        catch (ArgumentException exception)
        {
            return new(null, exception.Message);
        }

        if (calculation.ConsumptionKwh is null)
            return new(new(false, false, false, null, meter.Id, meter.SerialNumber, meter.CustomerId, meter.ZoneId,
                null, threshold, request.PeriodStart, request.PeriodEnd, null, null,
                "Opening or closing meter readings are not available for this period."));

        if (!calculation.ExceedsThreshold)
            return new(new(true, false, false, null, meter.Id, meter.SerialNumber, meter.CustomerId, meter.ZoneId,
                calculation.ConsumptionKwh, threshold, request.PeriodStart, request.PeriodEnd, null, null,
                "Consumption does not exceed the configured threshold."));

        var existing = await FindExistingAsync(meter.Id, request.PeriodStart, request.PeriodEnd, cancellationToken);
        if (existing is not null)
            return new(BuildResponse(existing, meter, calculation.ConsumptionKwh.Value, threshold,
                request.PeriodStart, request.PeriodEnd, alertCreated: false, alreadyEvaluated: true));

        var alert = new Alert
        {
            MeterId = meter.Id,
            Type = AlertType.HighConsumption,
            ConsumptionKwh = calculation.ConsumptionKwh,
            ThresholdKwh = threshold,
            PeriodStart = request.PeriodStart,
            PeriodEnd = request.PeriodEnd,
            Title = "High consumption detected",
            Description = string.Format(CultureInfo.InvariantCulture,
                "Recorded {0:N2} kWh for {1:dd MMM yyyy} to {2:dd MMM yyyy}; threshold {3:N2} kWh.",
                calculation.ConsumptionKwh.Value, request.PeriodStart, request.PeriodEnd, threshold),
            Severity = AlertSeverity.High,
            Status = AlertStatus.Open,
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.Alerts.Add(alert);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return new(BuildResponse(alert, meter, calculation.ConsumptionKwh.Value, threshold,
                request.PeriodStart, request.PeriodEnd, alertCreated: true, alreadyEvaluated: false));
        }
        catch (DbUpdateException exception) when (IsDuplicateHighConsumptionAlert(exception))
        {
            db.Entry(alert).State = EntityState.Detached;
            existing = await FindExistingAsync(meter.Id, request.PeriodStart, request.PeriodEnd, cancellationToken);
            if (existing is null)
                throw;

            return new(BuildResponse(existing, meter, calculation.ConsumptionKwh.Value, threshold,
                request.PeriodStart, request.PeriodEnd, alertCreated: false, alreadyEvaluated: true));
        }
    }

    private Task<Alert?> FindExistingAsync(int meterId, DateOnly periodStart, DateOnly periodEnd, CancellationToken ct) =>
        db.Alerts.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Type == AlertType.HighConsumption && x.MeterId == meterId &&
            x.PeriodStart == periodStart && x.PeriodEnd == periodEnd, ct);

    private static HighConsumptionEvaluationResponse BuildResponse(
        Alert alert,
        Meter meter,
        decimal consumption,
        decimal threshold,
        DateOnly periodStart,
        DateOnly periodEnd,
        bool alertCreated,
        bool alreadyEvaluated) =>
        new(true, alertCreated, alreadyEvaluated, alert.Id, meter.Id, meter.SerialNumber,
            meter.CustomerId, meter.ZoneId, consumption, threshold, periodStart, periodEnd,
            alert.Status, alert.CreatedAt,
            alreadyEvaluated ? "A high-consumption alert already exists for this meter and period."
                : "High-consumption alert created.");

    private static DateTimeOffset UtcStartOfDay(DateOnly date) =>
        new(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));

    private static bool IsDuplicateHighConsumptionAlert(DbUpdateException exception) =>
        exception.GetBaseException() is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: DuplicateIndexName
        };
}
