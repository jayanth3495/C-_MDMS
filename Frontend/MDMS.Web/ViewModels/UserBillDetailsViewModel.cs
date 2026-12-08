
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

    public string? ErrorMessage { get; set; }

    public bool IsPaid =>
        string.Equals(
            Status,
            "Paid",
            StringComparison.OrdinalIgnoreCase);
}
