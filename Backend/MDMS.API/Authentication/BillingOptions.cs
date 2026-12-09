namespace MDMS.API.Authentication;

public sealed class BillingOptions
{
    public const string SectionName = "Billing";
    public decimal TariffPerKwh { get; init; } = 8.25m;
}
