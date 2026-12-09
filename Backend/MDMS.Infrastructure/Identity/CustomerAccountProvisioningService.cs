using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;
using MDMS.Application;
using MDMS.Domain;
using MDMS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MDMS.Infrastructure.Identity;

public sealed class CustomerAccountProvisioningService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> users,
    RoleManager<IdentityRole<int>> roles,
    ILogger<CustomerAccountProvisioningService> logger) : ICustomerAccountProvisioningService
{
    private const string UpperChars = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string LowerChars = "abcdefghijkmnopqrstuvwxyz";
    private const string DigitChars = "23456789";
    private const string SymbolChars = "!@#$%^&*-_=+?";
    private const string AllChars = UpperChars + LowerChars + DigitChars + SymbolChars;

    public async Task<BulkCustomerProvisioningResult> ProvisionActiveCustomersAsync(
        string actor,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!await roles.RoleExistsAsync(MdmsRoles.EndUser))
        {
            var roleCreation = await roles.CreateAsync(new IdentityRole<int>(MdmsRoles.EndUser));
            if (!roleCreation.Succeeded)
            {
                throw new InvalidOperationException(
                    "Unable to initialize End-user role: " +
                    string.Join("; ", roleCreation.Errors.Select(e => e.Description)));
            }
        }

        var customers = await db.Customers
            .AsNoTracking()
            .OrderBy(x => x.Id)
            .ToListAsync(cancellationToken);

        var existingUsers = await db.Users
            .AsNoTracking()
            .Select(x => new { x.Id, x.CustomerId, x.NormalizedEmail, x.NormalizedUserName })
            .ToListAsync(cancellationToken);

        var existingCustomerIds = existingUsers
            .Where(x => x.CustomerId.HasValue)
            .Select(x => x.CustomerId!.Value)
            .ToHashSet();

        var existingEmails = existingUsers
            .Where(x => !string.IsNullOrWhiteSpace(x.NormalizedEmail))
            .Select(x => x.NormalizedEmail!)
            .ToHashSet(StringComparer.Ordinal);

        var existingUserNames = existingUsers
            .Where(x => !string.IsNullOrWhiteSpace(x.NormalizedUserName))
            .Select(x => x.NormalizedUserName!)
            .ToHashSet(StringComparer.Ordinal);

        var createdCredentials = new List<ProvisionedCustomerCredential>();
        var issues = new List<CustomerProvisioningIssue>();

        var accountsCreated = 0;
        var existingAccountsSkipped = 0;
        var invalidEmailsSkipped = 0;
        var failures = 0;

        foreach (var customer in customers)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var email = customer.Email?.Trim() ?? string.Empty;
            var fullName = customer.FullName?.Trim() ?? string.Empty;

            if (!customer.IsActive)
            {
                issues.Add(new(customer.Id, customer.CustomerNumber, fullName, email,
                    "InactiveCustomer", "Inactive customer was skipped."));
                continue;
            }

            if (existingCustomerIds.Contains(customer.Id))
            {
                existingAccountsSkipped++;
                continue;
            }

            if (!IsValidEmail(email))
            {
                invalidEmailsSkipped++;
                issues.Add(new(customer.Id, customer.CustomerNumber, fullName, email,
                    "InvalidEmail", "Customer does not have a valid email address."));
                continue;
            }

            var normalizedEmail = users.NormalizeEmail(email) ?? email.ToUpperInvariant();
            var normalizedUserName = users.NormalizeName(email) ?? email.ToUpperInvariant();

            if (existingEmails.Contains(normalizedEmail) ||
                existingUserNames.Contains(normalizedUserName) ||
                await users.FindByEmailAsync(email) is not null ||
                await users.FindByNameAsync(email) is not null)
            {
                var existingByEmail = await users.FindByEmailAsync(email) ?? await users.FindByNameAsync(email);
                if (existingByEmail?.CustomerId == customer.Id)
                {
                    existingCustomerIds.Add(customer.Id);
                    existingAccountsSkipped++;
                }
                else
                {
                    failures++;
                    issues.Add(new(customer.Id, customer.CustomerNumber, fullName, email,
                        "DuplicateEmail", "Email address is already associated with another Identity account."));
                }
                continue;
            }

            if (await db.Users.AsNoTracking().AnyAsync(x => x.CustomerId == customer.Id, cancellationToken))
            {
                existingCustomerIds.Add(customer.Id);
                existingAccountsSkipped++;
                continue;
            }

            var temporaryPassword = GenerateTemporaryPassword();
            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = fullName,
                CustomerId = customer.Id,
                ZoneId = customer.ZoneId,
                IsActive = true
            };

            var creation = await users.CreateAsync(user, temporaryPassword);
            if (!creation.Succeeded)
            {
                failures++;
                issues.Add(new(customer.Id, customer.CustomerNumber, fullName, email,
                    "UserCreationFailed", string.Join("; ", creation.Errors.Select(e => e.Description))));
                continue;
            }

            var roleAssignment = await users.AddToRoleAsync(user, MdmsRoles.EndUser);
            if (!roleAssignment.Succeeded)
            {
                await users.DeleteAsync(user);
                failures++;
                issues.Add(new(customer.Id, customer.CustomerNumber, fullName, email,
                    "RoleAssignmentFailed", string.Join("; ", roleAssignment.Errors.Select(e => e.Description))));
                continue;
            }

            var claimAssignment = await users.AddClaimAsync(
                user,
                new Claim(MdmsUserClaims.MustChangePassword, "true"));
            if (!claimAssignment.Succeeded)
            {
                await users.DeleteAsync(user);
                failures++;
                issues.Add(new(customer.Id, customer.CustomerNumber, fullName, email,
                    "ClaimAssignmentFailed", string.Join("; ", claimAssignment.Errors.Select(e => e.Description))));
                continue;
            }

            existingCustomerIds.Add(customer.Id);
            existingEmails.Add(normalizedEmail);
            existingUserNames.Add(normalizedUserName);

            accountsCreated++;
            createdCredentials.Add(new(
                customer.Id,
                customer.CustomerNumber,
                user.FullName,
                email,
                customer.ZoneId,
                user.Id,
                temporaryPassword));

            logger.LogInformation(
                "Provisioned End-user Identity account {UserId} for Customer {CustomerId}.",
                user.Id,
                customer.Id);
        }

        if (accountsCreated > 0)
        {
            db.AuditLogs.Add(new AuditLog
            {
                Actor = string.IsNullOrWhiteSpace(actor) ? "system" : actor,
                Action = "Bulk provisioned customer accounts",
                EntityType = "User",
                EntityId = "bulk",
                Details = $"Total={customers.Count}; Created={accountsCreated}; ExistingSkipped={existingAccountsSkipped}; InvalidEmailSkipped={invalidEmailsSkipped}; Failures={failures}.",
                OccurredAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        var hasPlaceholderDomain = createdCredentials.Any(c =>
            c.Email.EndsWith(".example", StringComparison.OrdinalIgnoreCase)) ||
            customers.Any(c => c.Email.EndsWith(".example", StringComparison.OrdinalIgnoreCase));

        var warning = hasPlaceholderDomain
            ? "Warning: Customer addresses under the .example reserved domain (such as *.mdms.example) cannot receive real emails. Distribute these one-time temporary credentials securely in development; they will not be displayed again."
            : "Temporary credentials are returned once only and are not stored in plaintext. Require customers to change their password on first login.";

        return new BulkCustomerProvisioningResult(
            TotalCustomers: customers.Count,
            AccountsCreated: accountsCreated,
            ExistingAccountsSkipped: existingAccountsSkipped,
            InvalidEmailsSkipped: invalidEmailsSkipped,
            Failures: failures,
            MustChangePasswordOnFirstLogin: true,
            EmailDeliveryWarning: warning,
            CreatedCredentials: createdCredentials,
            Issues: issues);
    }

    public static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return false;

        var trimmed = email.Trim();
        if (trimmed.Length > 254 || !MailAddress.TryCreate(trimmed, out var parsed) ||
            !string.Equals(parsed.Address, trimmed, StringComparison.Ordinal))
            return false;

        var atIndex = trimmed.IndexOf('@');
        var dotIndex = trimmed.LastIndexOf('.');
        return atIndex > 0 && dotIndex > atIndex + 1 && dotIndex < trimmed.Length - 1;
    }

    public static string GenerateTemporaryPassword(int length = 16)
    {
        if (length < 12)
            throw new ArgumentOutOfRangeException(nameof(length), "Temporary password length must be at least 12 characters.");

        var chars = new char[length];
        chars[0] = UpperChars[RandomNumberGenerator.GetInt32(UpperChars.Length)];
        chars[1] = UpperChars[RandomNumberGenerator.GetInt32(UpperChars.Length)];
        chars[2] = LowerChars[RandomNumberGenerator.GetInt32(LowerChars.Length)];
        chars[3] = LowerChars[RandomNumberGenerator.GetInt32(LowerChars.Length)];
        chars[4] = DigitChars[RandomNumberGenerator.GetInt32(DigitChars.Length)];
        chars[5] = DigitChars[RandomNumberGenerator.GetInt32(DigitChars.Length)];
        chars[6] = SymbolChars[RandomNumberGenerator.GetInt32(SymbolChars.Length)];
        chars[7] = SymbolChars[RandomNumberGenerator.GetInt32(SymbolChars.Length)];

        for (var i = 8; i < length; i++)
            chars[i] = AllChars[RandomNumberGenerator.GetInt32(AllChars.Length)];

        // Fisher-Yates shuffle using CSPRNG
        for (var i = length - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }

        // Spreadsheet applications evaluate a cell starting with = + - @ as a formula
        // (CSV injection). Keep the first character alphanumeric so an exported
        // credentials CSV can be opened safely without altering the password.
        if (!char.IsLetterOrDigit(chars[0]))
        {
            var swap = Array.FindIndex(chars, char.IsLetterOrDigit);
            (chars[0], chars[swap]) = (chars[swap], chars[0]);
        }

        return new string(chars);
    }
}
