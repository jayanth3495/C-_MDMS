
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MDMS.Infrastructure.Identity;

public static class IdentitySeeder
{
    private static readonly string[] Roles =
    [
        MdmsRoles.EnterpriseAdmin,
        MdmsRoles.ZoneAdmin,
        MdmsRoles.EndUser
    ];

    public static async Task SeedAsync(
        IServiceProvider services,
        IConfiguration configuration,
        bool isDevelopment)
    {
        using var scope = services.CreateScope();

        var roles = scope.ServiceProvider
            .GetRequiredService<RoleManager<IdentityRole<int>>>();

        var users = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var logger = scope.ServiceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("IdentitySeeder");

        foreach (var roleName in Roles)
        {
            if (!await roles.RoleExistsAsync(roleName))
            {
                Ensure(await roles.CreateAsync(
                    new IdentityRole<int>(roleName)));
            }
        }

        if (!isDevelopment)
            return;

        foreach (var section in configuration
                     .GetSection("DevelopmentUsers")
                     .GetChildren())
        {
            var email = section["Email"]?.Trim();
            var password = section["Password"];
            var fullName = section["FullName"]?.Trim();
            var role = section["Role"];

            var zoneId = ParseOptionalId(section["ZoneId"]);
            var customerId = ParseOptionalId(section["CustomerId"]);

            var resetPassword =
                bool.TryParse(section["ResetPassword"], out var shouldReset)
                && shouldReset;

            if (string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password) ||
                string.IsNullOrWhiteSpace(fullName) ||
                role is null ||
                !Roles.Contains(role, StringComparer.Ordinal))
            {
                logger.LogWarning(
                    "Skipping incomplete development Identity seed entry {SeedEntry}.",
                    section.Key);

                continue;
            }

            var existing = await users.FindByEmailAsync(email);

            if (existing is not null)
            {
                if (!existing.IsActive)
                {
                    existing.IsActive = true;
                    Ensure(await users.UpdateAsync(existing));
                }

                if (resetPassword)
                {
                    var resetToken =
                        await users.GeneratePasswordResetTokenAsync(existing);

                    var resetResult =
                        await users.ResetPasswordAsync(existing, resetToken, password);

                    if (!resetResult.Succeeded)
                    {
                        throw new InvalidOperationException(
                            $"Password reset failed for {email}: " +
                            string.Join(
                                "; ",
                                resetResult.Errors.Select(
                                    error => error.Description)));
                    }

                    logger.LogInformation(
                        "Development password reset completed for {Email}.",
                        email);
                }

                continue;
            }

            if ((role == MdmsRoles.ZoneAdmin && zoneId is null) ||
                (role == MdmsRoles.EndUser && customerId is null) ||
                (role != MdmsRoles.ZoneAdmin && zoneId is not null) ||
                (role != MdmsRoles.EndUser && customerId is not null))
            {
                logger.LogWarning(
                    "Skipping development user {Email}: the role scope is invalid.",
                    email);

                continue;
            }

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = fullName,
                ZoneId = zoneId,
                CustomerId = customerId,
                IsActive = true
            };

            var creation = await users.CreateAsync(user, password);

            if (!creation.Succeeded)
            {
                logger.LogInformation(
                    "Skipping development user {Email}: account creation failed validation: {Errors}",
                    email,
                    string.Join(
                        "; ",
                        creation.Errors.Select(error => error.Description)));

                continue;
            }

            var roleAssignment = await users.AddToRoleAsync(user, role);

            if (!roleAssignment.Succeeded)
            {
                await users.DeleteAsync(user);

                logger.LogInformation(
                    "Skipping development user {Email}: role assignment failed: {Errors}",
                    email,
                    string.Join(
                        "; ",
                        roleAssignment.Errors.Select(error => error.Description)));
            }
        }
    }

    private static int? ParseOptionalId(string? value) =>
        int.TryParse(
            value,
            System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture,
            out var id)
            ? id
            : null;

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                string.Join(
                    "; ",
                    result.Errors.Select(error => error.Description)));
        }
    }
}
