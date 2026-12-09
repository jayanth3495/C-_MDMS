
using MDMS.Domain;

namespace MDMS.Application;

public sealed record PaymentResponse(
    int Id,
    int BillId,
    string ReferenceNumber,
    decimal Amount,
    PaymentMethod Method,
    PaymentStatus Status,
    DateTimeOffset CreatedAt);

public interface IPaymentService
{
    Task<ServiceResult<PaymentResponse>> MakePaymentAsync(
        int billId,
        int customerId,
        PaymentMethod method,
        CancellationToken cancellationToken);

    Task<ServiceResult<IReadOnlyList<PaymentResponse>>> GetPaymentHistoryAsync(
        int billId,
        int customerId,
        CancellationToken cancellationToken);
}
