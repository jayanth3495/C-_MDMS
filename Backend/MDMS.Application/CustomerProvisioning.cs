namespace MDMS.Application;

public sealed record ProvisionedCustomerCredential(
    int CustomerId,
    string CustomerNumber,
    string FullName,
    string Email,
    int ZoneId,
    int UserId,
    string TemporaryPassword);

public sealed record CustomerProvisioningIssue(
    int CustomerId,
    string CustomerNumber,
    string FullName,
    string Email,
    string ReasonCode,
    string Message);

public sealed record BulkCustomerProvisioningResult(
    int TotalCustomers,
    int AccountsCreated,
    int ExistingAccountsSkipped,
    int InvalidEmailsSkipped,
    int Failures,
    bool MustChangePasswordOnFirstLogin,
    string EmailDeliveryWarning,
    IReadOnlyList<ProvisionedCustomerCredential> CreatedCredentials,
    IReadOnlyList<CustomerProvisioningIssue> Issues);

public interface ICustomerAccountProvisioningService
{
    Task<BulkCustomerProvisioningResult> ProvisionActiveCustomersAsync(
        string actor,
        CancellationToken cancellationToken);
}
