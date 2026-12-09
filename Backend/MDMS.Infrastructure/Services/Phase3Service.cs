using MDMS.Application;
using MDMS.Domain;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Globalization;

namespace MDMS.Infrastructure.Services;

public sealed class Phase3Service(
    ApplicationDbContext db,
    IConfiguration configuration,
    IMeterCommandPublisher publisher,
    ILogger<Phase3Service> logger) : IPhase3Service
{
    public async Task<ServiceResult<BillResponse>> GenerateBillAsync(int zoneId, GenerateBillRequest request, CancellationToken ct)
    {
        if (request.PeriodEnd <= request.PeriodStart)
            return new ServiceResult<BillResponse>(null, "Billing period end must be after period start.");
        var meter = await db.Meters.AsNoTracking()
            .Include(x => x.Customer)
            .SingleOrDefaultAsync(x => x.Id == request.MeterId, ct);
        if (meter is null) return new ServiceResult<BillResponse>(null, "Meter not found.", NotFound: true);
        if (meter.ZoneId != zoneId) return new ServiceResult<BillResponse>(null, "The meter belongs to another zone.", Forbidden: true);

        var duplicate = await db.Bills.AsNoTracking().AnyAsync(x =>
            x.MeterId == request.MeterId && x.PeriodStart == request.PeriodStart && x.PeriodEnd == request.PeriodEnd, ct);
        if (duplicate) return new ServiceResult<BillResponse>(null, "A bill already exists for this meter and billing period.", Conflict: true);

        var opening = await db.MeterReadings.AsNoTracking()
            .Where(x => x.MeterId == meter.Id && x.ReadAt >= request.PeriodStart)
            .OrderBy(x => x.ReadAt).FirstOrDefaultAsync(ct);
        if (opening is null)
            return new ServiceResult<BillResponse>(null, "No opening reading is available for the billing period.");
        var closing = await db.MeterReadings.AsNoTracking()
            .Where(x => x.MeterId == meter.Id && x.ReadAt > opening.ReadAt && x.ReadAt <= request.PeriodEnd)
            .OrderByDescending(x => x.ReadAt).FirstOrDefaultAsync(ct);
        if (closing is null)
            return new ServiceResult<BillResponse>(null, "No closing reading is available for the billing period.");

        decimal consumption;
        try { consumption = Phase3Calculations.CalculateConsumption(opening.CumulativeKwh, closing.CumulativeKwh); }
        catch (ArgumentException exception) { return new ServiceResult<BillResponse>(null, exception.Message); }
        var tariff = await db.Settings.AsNoTracking().Where(x => x.Key == "billing.ratePerKwh")
            .Select(x => x.Value).SingleOrDefaultAsync(ct);
        if (!decimal.TryParse(tariff ?? configuration["Billing:TariffPerKwh"], NumberStyles.Any, CultureInfo.InvariantCulture, out var rate) || rate < 0)
            return new ServiceResult<BillResponse>(null, "A valid fixed tariff is not configured.");
        decimal amount;
        try { amount = Phase3Calculations.CalculateFixedTariffAmount(consumption, rate); }
        catch (ArgumentException exception) { return new ServiceResult<BillResponse>(null, exception.Message); }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var bill = new Bill
        {
            CustomerId = meter.CustomerId, MeterId = meter.Id,
            BillNumber = $"BILL-{meter.SerialNumber}-{request.PeriodEnd:yyyyMMdd}-{Guid.NewGuid():N}".ToUpperInvariant()[..40],
            PeriodStart = request.PeriodStart, PeriodEnd = request.PeriodEnd,
            IssuedAt = DateTimeOffset.UtcNow, DueAt = request.PeriodEnd.AddDays(15),
            ConsumptionKwh = consumption, Amount = amount, Status = BillStatus.Unpaid
        };
        db.Bills.Add(bill);
        try { await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct); }
        catch (DbUpdateException) { await transaction.RollbackAsync(ct); return new ServiceResult<BillResponse>(null, "A bill already exists for this meter and billing period.", Conflict: true); }
        return new ServiceResult<BillResponse>(new BillResponse(bill.Id, bill.CustomerId, meter.Customer?.FullName ?? "", bill.BillNumber, bill.PeriodStart, bill.PeriodEnd, bill.IssuedAt, bill.DueAt, bill.ConsumptionKwh, bill.Amount, bill.Status));
    }

    public async Task<IReadOnlyList<BillResponse>> GetZoneBillsAsync(int zoneId, CancellationToken ct) =>
        await db.Bills.AsNoTracking().Where(x => x.Customer!.ZoneId == zoneId)
            .OrderByDescending(x => x.IssuedAt)
            .Select(x => new BillResponse(x.Id, x.CustomerId, x.Customer!.FullName, x.BillNumber, x.PeriodStart, x.PeriodEnd, x.IssuedAt, x.DueAt, x.ConsumptionKwh, x.Amount, x.Status))
            .ToListAsync(ct);

    public async Task<ServiceResult<PaymentResponse>> MockPaymentAsync(int zoneId, int billId, MockPaymentRequest request, CancellationToken ct)
    {
        var bill = await db.Bills.Include(x => x.Customer).SingleOrDefaultAsync(x => x.Id == billId, ct);
        if (bill is null) return new ServiceResult<PaymentResponse>(null, "Bill not found.", NotFound: true);
        if (bill.Customer?.ZoneId != zoneId) return new ServiceResult<PaymentResponse>(null, "The bill belongs to another zone.", Forbidden: true);
        return await CreateMockPaymentAsync(bill, request, ct);
    }

    public async Task<ServiceResult<PaymentResponse>> MockCustomerPaymentAsync(int customerId, int billId, MockPaymentRequest request, CancellationToken ct)
    {
        var bill = await db.Bills.SingleOrDefaultAsync(x => x.Id == billId, ct);
        if (bill is null) return new ServiceResult<PaymentResponse>(null, "Bill not found.", NotFound: true);
        if (bill.CustomerId != customerId) return new ServiceResult<PaymentResponse>(null, "The bill belongs to another customer.", Forbidden: true);
        return await CreateMockPaymentAsync(bill, request, ct);
    }

    private async Task<ServiceResult<PaymentResponse>> CreateMockPaymentAsync(Bill bill, MockPaymentRequest request, CancellationToken ct)
    {
        if (bill.Status == BillStatus.Paid)
            return new ServiceResult<PaymentResponse>(null, "This bill has already been paid.", Conflict: true);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var success = request.SimulateSuccess == 1;
        var payment = new PaymentTransaction
        {
            BillId = bill.Id, ReferenceNumber = $"MOCK-{Guid.NewGuid():N}".ToUpperInvariant(),
            Amount = bill.Amount, Method = request.Method, Status = success ? PaymentStatus.Succeeded : PaymentStatus.Failed,
            AttemptedAt = DateTimeOffset.UtcNow
        };
        db.PaymentTransactions.Add(payment);
        if (success) bill.Status = BillStatus.Paid;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new ServiceResult<PaymentResponse>(new PaymentResponse(payment.Id, payment.BillId, payment.ReferenceNumber, payment.Amount, payment.Method, payment.Status, payment.AttemptedAt));
    }

    public async Task<IReadOnlyList<PaymentResponse>> GetPaymentHistoryAsync(int zoneId, int billId, CancellationToken ct) =>
        await db.PaymentTransactions.AsNoTracking()
            .Where(x => x.BillId == billId && x.Bill!.Customer!.ZoneId == zoneId)
            .OrderByDescending(x => x.AttemptedAt)
            .Select(x => new PaymentResponse(x.Id, x.BillId, x.ReferenceNumber, x.Amount, x.Method, x.Status, x.AttemptedAt))
            .ToListAsync(ct);

    public async Task<ServiceResult<IReadOnlyList<PaymentResponse>>> GetCustomerPaymentHistoryAsync(int customerId, int billId, CancellationToken ct)
    {
        var bill = await db.Bills.AsNoTracking().SingleOrDefaultAsync(x => x.Id == billId, ct);
        if (bill is null) return new ServiceResult<IReadOnlyList<PaymentResponse>>(null, "Bill not found.", NotFound: true);
        if (bill.CustomerId != customerId) return new ServiceResult<IReadOnlyList<PaymentResponse>>(null, "The bill belongs to another customer.", Forbidden: true);
        var history = await db.PaymentTransactions.AsNoTracking().Where(x => x.BillId == billId)
            .OrderByDescending(x => x.AttemptedAt)
            .Select(x => new PaymentResponse(x.Id, x.BillId, x.ReferenceNumber, x.Amount, x.Method, x.Status, x.AttemptedAt))
            .ToListAsync(ct);
        return new ServiceResult<IReadOnlyList<PaymentResponse>>(history);
    }

    public async Task<ServiceResult<AlertResponse>> EvaluateAlertAsync(int zoneId, EvaluateAlertRequest request, CancellationToken ct)
    {
        var meter = await db.Meters.Include(x => x.Customer).SingleOrDefaultAsync(x => x.Id == request.MeterId, ct);
        if (meter is null) return new ServiceResult<AlertResponse>(null, "Meter not found.", NotFound: true);
        if (meter.ZoneId != zoneId) return new ServiceResult<AlertResponse>(null, "The meter belongs to another zone.", Forbidden: true);
        var existing = await db.Alerts.AsNoTracking().SingleOrDefaultAsync(x =>
            x.MeterId == meter.Id && x.EvaluationStart == request.PeriodStart && x.EvaluationEnd == request.PeriodEnd, ct);
        if (existing is not null)
            return new ServiceResult<AlertResponse>(new AlertResponse(existing.Id, existing.MeterId, meter.SerialNumber, existing.Title, existing.Description, existing.Severity, existing.Status, existing.CreatedAt));

        var opening = await db.MeterReadings.AsNoTracking().Where(x => x.MeterId == meter.Id && x.ReadAt <= request.PeriodStart).OrderByDescending(x => x.ReadAt).FirstOrDefaultAsync(ct);
        var closing = await db.MeterReadings.AsNoTracking().Where(x => x.MeterId == meter.Id && x.ReadAt <= request.PeriodEnd).OrderByDescending(x => x.ReadAt).FirstOrDefaultAsync(ct);
        if (opening is null || closing is null) return new ServiceResult<AlertResponse>(null, "Readings are not available for the selected period.");
        var consumption = Phase3Calculations.CalculateConsumption(opening.CumulativeKwh, closing.CumulativeKwh);
        var zoneSetting = await db.ZoneSettings.AsNoTracking().SingleOrDefaultAsync(x => x.ZoneId == zoneId, ct);
        var threshold = zoneSetting?.HighConsumptionThreshold ?? 200m;
        if (!Phase3Calculations.IsHighConsumption(consumption, threshold))
            return new ServiceResult<AlertResponse>(null, "Consumption is at or below the configured threshold.");

        var alert = new Alert
        {
            MeterId = meter.Id, ZoneId = zoneId, ConsumptionKwh = consumption, ThresholdKwh = threshold,
            EvaluationStart = request.PeriodStart, EvaluationEnd = request.PeriodEnd,
            Title = "High consumption detected", Description = $"{meter.SerialNumber} consumed {consumption:N2} kWh, exceeding the threshold of {threshold:N2} kWh.",
            Severity = AlertSeverity.High, Status = AlertStatus.Open, CreatedAt = DateTimeOffset.UtcNow
        };
        db.Alerts.Add(alert);
        await db.SaveChangesAsync(ct);
        return new ServiceResult<AlertResponse>(new AlertResponse(alert.Id, meter.Id, meter.SerialNumber, alert.Title, alert.Description, alert.Severity, alert.Status, alert.CreatedAt));
    }

    public async Task<ServiceResult<AlertResponse>> EvaluateCustomerAlertAsync(int customerId, EvaluateAlertRequest request, CancellationToken ct)
    {
        var meter = await db.Meters.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.MeterId, ct);
        if (meter is null) return new ServiceResult<AlertResponse>(null, "Meter not found.", NotFound: true);
        if (meter.CustomerId != customerId) return new ServiceResult<AlertResponse>(null, "The meter belongs to another customer.", Forbidden: true);
        return await EvaluateAlertAsync(meter.ZoneId, request, ct);
    }

    public async Task<IReadOnlyList<AlertResponse>> GetZoneAlertsAsync(int zoneId, CancellationToken ct) =>
        await db.Alerts.AsNoTracking().Where(x => x.Meter!.ZoneId == zoneId)
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new AlertResponse(x.Id, x.MeterId, x.Meter!.SerialNumber, x.Title, x.Description, x.Severity, x.Status, x.CreatedAt))
            .ToListAsync(ct);

    public async Task<ServiceResult<BulkCommandRequestResponse>> CreateBulkCommandsAsync(int zoneId, int userId, BulkCommandRequestDto request, CancellationToken ct)
    {
        var meterIds = request.MeterIds.Distinct().ToArray();
        if (meterIds.Length == 0) return new ServiceResult<BulkCommandRequestResponse>(null, "Select at least one meter.");
        var meters = await db.Meters.AsNoTracking().Where(x => meterIds.Contains(x.Id)).ToListAsync(ct);
        if (meters.Count != meterIds.Length) return new ServiceResult<BulkCommandRequestResponse>(null, "One or more meter IDs are invalid.", NotFound: true);
        if (meters.Any(x => x.ZoneId != zoneId)) return new ServiceResult<BulkCommandRequestResponse>(null, "One or more meters belong to another zone.", Forbidden: true);
        var type = request.CommandType;
        if (type is not (MeterCommandType.PingMeter or MeterCommandType.RequestLatestReading))
            return new ServiceResult<BulkCommandRequestResponse>(null, "Invalid meter command type.");

        var bulk = new BulkCommandRequest { Id = Guid.NewGuid(), ZoneId = zoneId, RequestedByUserId = userId, CommandType = type, RequestedAt = DateTimeOffset.UtcNow };
        db.BulkCommandRequests.Add(bulk);
        var items = meterIds.Select(meterId => new BulkMeterCommand
        {
            Id = Guid.NewGuid(), RequestId = bulk.Id, MeterId = meterId, Status = MeterCommandStatus.Pending, AttemptCount = 0
        }).ToList();
        db.BulkMeterCommands.AddRange(items);
        await db.SaveChangesAsync(ct);

        foreach (var item in items)
        {
            await db.BulkMeterCommands
                .Where(x => x.Id == item.Id && x.Status == MeterCommandStatus.Pending)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(x => x.Status, MeterCommandStatus.Queued),
                    ct);
            item.Status = MeterCommandStatus.Queued;

            try
            {
                await publisher.PublishAsync(item.Id, bulk.Id, item.MeterId, type, ct);
            }
            catch (OperationCanceledException)
            {
                await ResetQueuedCommandAsync(item.Id, CancellationToken.None);
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(exception,
                    "Failed to publish meter command {CommandId} for request {RequestId}.",
                    item.Id, bulk.Id);
                await ResetQueuedCommandAsync(item.Id, ct);
                item.Status = MeterCommandStatus.Pending;
            }
        }

        var meterSerialNumbers = meters.ToDictionary(x => x.Id, x => x.SerialNumber);
        var initialCommands = items
            .OrderBy(x => x.MeterId)
            .Select(x => new BulkCommandItemResponse(
                x.Id,
                x.MeterId,
                meterSerialNumbers[x.MeterId],
                x.Status,
                null,
                null,
                null,
                0))
            .ToList();
        return new ServiceResult<BulkCommandRequestResponse>(
            new BulkCommandRequestResponse(bulk.Id, bulk.ZoneId, bulk.CommandType, bulk.RequestedAt, initialCommands));
    }

    private Task<int> ResetQueuedCommandAsync(Guid commandId, CancellationToken ct) =>
        db.BulkMeterCommands
            .Where(x => x.Id == commandId && x.Status == MeterCommandStatus.Queued)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(x => x.Status, MeterCommandStatus.Pending),
                ct);

    public async Task<ServiceResult<BulkCommandRequestResponse>> GetBulkRequestAsync(int zoneId, Guid requestId, CancellationToken ct)
    {
        var exists = await db.BulkCommandRequests.AsNoTracking().AnyAsync(x => x.Id == requestId && x.ZoneId == zoneId, ct);
        return exists ? new ServiceResult<BulkCommandRequestResponse>(await MapBulkAsync(requestId, ct)) :
            new ServiceResult<BulkCommandRequestResponse>(null, "Bulk command request not found.", NotFound: true);
    }

    public async Task<ServiceResult<IReadOnlyList<BulkCommandItemResponse>>> GetBulkCommandsAsync(int zoneId, Guid requestId, CancellationToken ct)
    {
        var exists = await db.BulkCommandRequests.AsNoTracking().AnyAsync(x => x.Id == requestId && x.ZoneId == zoneId, ct);
        if (!exists) return new ServiceResult<IReadOnlyList<BulkCommandItemResponse>>(null, "Bulk command request not found.", NotFound: true);
        var bulk = await MapBulkAsync(requestId, ct);
        return new ServiceResult<IReadOnlyList<BulkCommandItemResponse>>(bulk.Commands);
    }

    private async Task<BulkCommandRequestResponse> MapBulkAsync(Guid requestId, CancellationToken ct)
    {
        var request = await db.BulkCommandRequests.AsNoTracking().SingleAsync(x => x.Id == requestId, ct);
        var commands = await db.BulkMeterCommands.AsNoTracking().Include(x => x.Meter)
            .Where(x => x.RequestId == requestId)
            .OrderBy(x => x.MeterId)
            .Select(x => new BulkCommandItemResponse(x.Id, x.MeterId, x.Meter!.SerialNumber, x.Status, x.Result, x.StartedAt, x.CompletedAt, x.AttemptCount))
            .ToListAsync(ct);
        return new BulkCommandRequestResponse(request.Id, request.ZoneId, request.CommandType, request.RequestedAt, commands);
    }

    public async Task<Phase3ZoneDashboardResponse> GetZoneDashboardAsync(int zoneId, DateTimeOffset periodStart, DateTimeOffset periodEnd, CancellationToken ct)
    {
        var zone = await db.Zones.AsNoTracking().SingleAsync(x => x.Id == zoneId, ct);
        var meters = db.Meters.AsNoTracking().Where(x => x.ZoneId == zoneId);
        var bills = db.Bills.AsNoTracking().Where(x => x.Customer!.ZoneId == zoneId && x.IssuedAt >= periodStart && x.IssuedAt <= periodEnd);
        var recentActivity = await db.MeterReadings.AsNoTracking().Where(x => x.Meter!.ZoneId == zoneId)
            .OrderByDescending(x => x.ReadAt).Take(10)
            .Select(x => new MeterReadingResponse(x.Id, x.MeterId, x.Meter!.SerialNumber, x.ReadAt, x.ConsumptionKwh, x.CumulativeKwh)).ToListAsync(ct);
        var recentAlerts = await db.Alerts.AsNoTracking().Where(x => x.Meter!.ZoneId == zoneId).OrderByDescending(x => x.CreatedAt).Take(10)
            .Select(x => new AlertResponse(x.Id, x.MeterId, x.Meter!.SerialNumber, x.Title, x.Description, x.Severity, x.Status, x.CreatedAt)).ToListAsync(ct);
        var recentBills = await db.Bills.AsNoTracking().Where(x => x.Customer!.ZoneId == zoneId).OrderByDescending(x => x.IssuedAt).Take(10)
            .Select(x => new BillResponse(x.Id, x.CustomerId, x.Customer!.FullName, x.BillNumber, x.PeriodStart, x.PeriodEnd, x.IssuedAt, x.DueAt, x.ConsumptionKwh, x.Amount, x.Status)).ToListAsync(ct);
        var consumption = await db.MeterReadings.AsNoTracking().Where(x => x.Meter!.ZoneId == zoneId && x.ReadAt >= periodStart && x.ReadAt <= periodEnd)
            .GroupBy(x => x.ReadAt.Date)
            .Select(x => new ConsumptionBucketResponse(x.Key.ToString("yyyy-MM-dd"), x.Sum(r => r.ConsumptionKwh), x.Count())).ToListAsync(ct);
        return new Phase3ZoneDashboardResponse(zoneId, zone.Name, await meters.CountAsync(ct), await db.Customers.CountAsync(x => x.ZoneId == zoneId, ct),
            await bills.CountAsync(ct), await bills.CountAsync(x => x.Status == BillStatus.Paid, ct), await bills.CountAsync(x => x.Status != BillStatus.Paid, ct),
            await db.Alerts.CountAsync(x => x.Meter!.ZoneId == zoneId && x.Severity == AlertSeverity.High, ct),
            await db.BulkCommandRequests.CountAsync(x => x.ZoneId == zoneId, ct),
            recentActivity, recentAlerts, recentBills, consumption);
    }
}
