using MDMS.Application;
using MDMS.Domain;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace MDMS.Infrastructure.Services;

internal sealed class BillingService(
    ApplicationDbContext db,
    IOptions<BillingOptions> options) : IBillingService
{
    public async Task<ServiceResult<GeneratedBillResponse>> GenerateBillAsync(
        int meterId,
        DateOnly periodStart,
        DateOnly periodEnd,
        int? zoneScopeId,
        CancellationToken cancellationToken)
    {
        if (periodEnd <= periodStart || periodStart.Year < 2000 || periodEnd.Year > 2200)
            return new(null, "Billing end date must be later than the start date and within years 2000 to 2200.");

        if (options.Value.TariffPerKwh <= 0)
            return new(null, "Configured billing tariff must be positive.");

        var meterQuery = db.Meters
            .Include(x => x.Customer)
            .AsQueryable();
        if (zoneScopeId.HasValue)
            meterQuery = meterQuery.Where(x => x.ZoneId == zoneScopeId.Value);

        var meter = await meterQuery.SingleOrDefaultAsync(
            x => x.Id == meterId,
            cancellationToken);
        if (meter is null)
            return new(null, NotFound: true);

        var start = UtcStartOfDay(periodStart);
        var endExclusive = UtcStartOfDay(periodEnd.AddDays(1));
        var end = endExclusive.AddTicks(-1);

        if (await db.Bills.AnyAsync(
                x => x.MeterId == meterId &&
                     x.PeriodStart == start &&
                     x.PeriodEnd == end,
                cancellationToken))
        {
            return new(null, "A bill already exists for this meter and billing period.", Conflict: true);
        }

        var opening = await db.MeterReadings
            .AsNoTracking()
            .Where(x => x.MeterId == meterId && x.ReadAt <= start)
            .OrderByDescending(x => x.ReadAt)
            .FirstOrDefaultAsync(cancellationToken);
        var closing = await db.MeterReadings
            .AsNoTracking()
            .Where(x => x.MeterId == meterId && x.ReadAt > start && x.ReadAt < endExclusive)
            .OrderByDescending(x => x.ReadAt)
            .FirstOrDefaultAsync(cancellationToken);
        BillingCalculation calculation;
        try
        {
            calculation = FixedRateBillCalculator.Calculate(
                opening?.CumulativeKwh,
                closing?.CumulativeKwh,
                options.Value.TariffPerKwh);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return new(null, exception.Message);
        }

        var generatedAt = DateTimeOffset.UtcNow;
        var bill = new Bill
        {
            CustomerId = meter.CustomerId,
            MeterId = meter.Id,
            BillNumber = $"BILL-{meter.Id:000000}-{periodStart:yyyyMMdd}-{periodEnd:yyyyMMdd}",
            PeriodStart = start,
            PeriodEnd = end,
            IssuedAt = generatedAt,
            DueAt = end.AddDays(15),
            OpeningReading = calculation.OpeningReading,
            ClosingReading = calculation.ClosingReading,
            ConsumptionKwh = calculation.ConsumptionKwh,
            TariffPerKwh = calculation.TariffPerKwh,
            Amount = calculation.Amount,
            Status = BillStatus.Unpaid
        };

        db.Bills.Add(bill);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsDuplicateBill(exception))
        {
            return new(null, "A bill already exists for this meter and billing period.", Conflict: true);
        }

        return new(new GeneratedBillResponse(
            bill.Id,
            bill.CustomerId,
            meter.Id,
            meter.SerialNumber,
            bill.BillNumber,
            bill.PeriodStart,
            bill.PeriodEnd,
            calculation.OpeningReading,
            calculation.ClosingReading,
            calculation.ConsumptionKwh,
            calculation.TariffPerKwh,
            calculation.Amount,
            bill.Status,
            bill.IssuedAt));
    }

    private static DateTimeOffset UtcStartOfDay(DateOnly date) =>
        new(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));

    private static bool IsDuplicateBill(DbUpdateException exception) =>
        exception.GetBaseException() is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "IX_Bills_MeterId_PeriodStart_PeriodEnd" or "IX_Bills_BillNumber"
        };
}
