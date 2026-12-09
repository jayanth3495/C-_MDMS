namespace MDMS.Web.ViewModels;

/// <summary>Enterprise Admin Customer Account Management page.</summary>
public sealed class CustomerAccountsViewModel
{
    public IReadOnlyList<CustomerAccountRowViewModel> Accounts { get; set; } = [];
    public string? AccountsError { get; set; }

    /// <summary>Present only on the response to a provisioning request; never stored.</summary>
    public ProvisioningResultViewModel? Result { get; set; }
    public string? ProvisioningError { get; set; }

    public int WithLoginCount => Accounts.Count(x => x.HasLogin);
    public int WithoutLoginCount => Accounts.Count(x => !x.HasLogin);
}

public sealed class CustomerAccountRowViewModel
{
    public int CustomerId { get; set; }
    public string CustomerNumber { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string ZoneName { get; set; } = string.Empty;
    public bool CustomerActive { get; set; }
    public bool HasLogin { get; set; }
    public bool? AccountActive { get; set; }

    /// <summary>Status of the actual Identity account linked to the customer.</summary>
    public string AccountStatus => !HasLogin ? "No login" : AccountActive == true ? "Active" : "Inactive";
}

public sealed class ProvisioningResultViewModel
{
    public int TotalCustomers { get; set; }
    public int AccountsCreated { get; set; }
    public int ExistingAccountsSkipped { get; set; }
    public int InvalidEmailsSkipped { get; set; }
    public int Failures { get; set; }
    public bool MustChangePasswordOnFirstLogin { get; set; }
    public string EmailDeliveryWarning { get; set; } = string.Empty;
    public IReadOnlyList<ProvisionedCredentialViewModel> Credentials { get; set; } = [];
    public IReadOnlyList<ProvisioningIssueViewModel> Issues { get; set; } = [];
    public string CredentialsCsv { get; set; } = string.Empty;
}

public sealed class ProvisionedCredentialViewModel
{
    public int CustomerId { get; set; }
    public string CustomerNumber { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int ZoneId { get; set; }
    public int UserId { get; set; }
    public string TemporaryPassword { get; set; } = string.Empty;
}

public sealed class ProvisioningIssueViewModel
{
    public int CustomerId { get; set; }
    public string CustomerNumber { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string ReasonCode { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}
