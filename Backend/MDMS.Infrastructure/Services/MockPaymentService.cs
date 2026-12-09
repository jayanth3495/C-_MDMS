
using MDMS.Application;
using MDMS.Domain;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MDMS.Infrastructure.Services;

internal sealed class MockPaymentService(ApplicationDbContext db)
    : IPaymentService
{
    public async Task<ServiceResult<PaymentResponse>> MakePaymentAsync(
        int billId,
        int customerId,
        PaymentMethod method,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(method))
        {
            return new(null, "Invalid payment method.");
        }

        await using var transaction =
            await db.Database.BeginTransactionAsync(cancellationToken);

        // Only the owner of the bill can make a payment.
        // Lock the bill row so concurrent requests for the same bill serialize.
        // PostgreSQL READ COMMITTED then rechecks the row after waiting, allowing
        // the second request to observe the first successful payment as Paid.
        var bill = await db.Bills
            .FromSqlInterpolated($"""
                SELECT * FROM "Bills"
                WHERE "Id" = {billId} AND "CustomerId" = {customerId}
                FOR UPDATE
                """)
            .SingleOrDefaultAsync(cancellationToken);

        if (bill is null)
        {
            return new(null, NotFound: true);
        }

        // A paid bill cannot be paid again.
        if (bill.Status == BillStatus.Paid)
        {
            return new(null, "This bill has already been paid.", Conflict: true);
        }

        if (bill.Status is not (BillStatus.Unpaid or BillStatus.Pending or BillStatus.Overdue))
        {
            return new(null, "This bill is not eligible for payment.", Conflict: true);
        }

        // Additional protection against duplicate successful transactions.
        var successfulPaymentExists = await db.PaymentTransactions
            .AnyAsync(
                x => x.BillId == billId &&
                     x.Status == PaymentStatus.Succeeded,
                cancellationToken);

        if (successfulPaymentExists)
        {
            return new(null, "A successful payment already exists for this bill.",
                Conflict: true);
        }

        // Simulate an 80% success rate and a 20% failure rate.
        // No real payment provider or payment credentials are used.
        var paymentSucceeded = Random.Shared.Next(100) < 80;

        var payment = new PaymentTransaction
        {
            BillId = bill.Id,
            ReferenceNumber =
                $"MDMS-{DateTimeOffset.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}",
            Amount = bill.Amount,
            Method = method,
            Status = paymentSucceeded
                ? PaymentStatus.Succeeded
                : PaymentStatus.Failed,
            CreatedAt = DateTimeOffset.UtcNow
        };

        db.PaymentTransactions.Add(payment);

        // Only successful payments update the bill status.
        if (paymentSucceeded)
        {
            bill.Status = BillStatus.Paid;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.GetBaseException() is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "IX_PaymentTransactions_BillId"
            })
        {
            return new(null, "A successful payment already exists for this bill.",
                Conflict: true);
        }

        var response = ToResponse(payment);

        return new ServiceResult<PaymentResponse>(
            response,
            paymentSucceeded
                ? null
                : "Simulated payment failed. The bill status remains unchanged.");
    }

    public async Task<ServiceResult<IReadOnlyList<PaymentResponse>>>
        GetPaymentHistoryAsync(
            int billId,
            int customerId,
            CancellationToken cancellationToken)
    {
        // Verify bill ownership before exposing payment history.
        var billExists = await db.Bills
            .AnyAsync(
                x => x.Id == billId && x.CustomerId == customerId,
                cancellationToken);

        if (!billExists)
        {
            return new(null, NotFound: true);
        }

        var payments = await db.PaymentTransactions
            .AsNoTracking()
            .Where(x => x.BillId == billId)
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new PaymentResponse(
                x.Id,
                x.BillId,
                x.ReferenceNumber,
                x.Amount,
                x.Method,
                x.Status,
                x.CreatedAt))
            .ToListAsync(cancellationToken);

        return new ServiceResult<IReadOnlyList<PaymentResponse>>(payments);
    }

    private static PaymentResponse ToResponse(PaymentTransaction payment)
    {
        return new PaymentResponse(
            payment.Id,
            payment.BillId,
            payment.ReferenceNumber,
            payment.Amount,
            payment.Method,
            payment.Status,
            payment.CreatedAt);
    }
}
