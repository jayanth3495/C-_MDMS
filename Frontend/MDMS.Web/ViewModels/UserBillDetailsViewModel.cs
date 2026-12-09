
namespace MDMS.Web.ViewModels;

public sealed class UserBillDetailsViewModel
{
    public int Id { get; set; }

    public int CustomerId { get; set; }

    public string CustomerName { get; set; } = string.Empty;

    public string BillNumber { get; set; } = string.Empty;

    public DateTimeOffset PeriodStart { get; set; }

    public DateTimeOffset PeriodEnd { get; set; }

    public DateTimeOffset IssuedAt { get; set; }

    public DateTimeOffset DueAt { get; set; }

    public decimal ConsumptionKwh { get; set; }

    public decimal Amount { get; set; }

    public string Status { get; set; } = string.Empty;

    // Billing-generation metadata. Null for historical bills whose metadata was not recovered;
    // the view shows "Not recorded" instead of inventing a value.
    public string? MeterNumber { get; set; }

    public decimal? OpeningReading { get; set; }

    public decimal? ClosingReading { get; set; }

    public decimal? TariffPerKwh { get; set; }

    public string? ErrorMessage { get; set; }

    public IReadOnlyList<PaymentHistoryItemViewModel> PaymentHistory { get; set; } = [];

    public string? PaymentHistoryError { get; set; }

    public bool IsAdminView { get; set; }

    public bool IsPaid =>
        string.Equals(
            Status,
            "Paid",
            StringComparison.OrdinalIgnoreCase);

    public bool CanPay => !IsAdminView && (
        string.Equals(Status, "Unpaid", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(Status, "Pending", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(Status, "Overdue", StringComparison.OrdinalIgnoreCase));
}

public sealed class PaymentHistoryItemViewModel
{
    public string ReferenceNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Method { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }

    public bool IsHistoricalDemo =>
        ReferenceNumber.StartsWith("DEMO-", StringComparison.OrdinalIgnoreCase);
}
