using MDMS.Application;
using MDMS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Infrastructure.Identity;

public sealed class IdentityAuthenticationService(UserManager<ApplicationUser> users, ApplicationDbContext db) : IAuthenticationService
{
    public async Task<AuthenticatedUser?> ValidateCredentialsAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null || !user.IsActive || !user.EmailConfirmed)
            return null;
        if (await users.IsLockedOutAsync(user))
            return null;
        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            await users.AccessFailedAsync(user);
            return null;
        }
        await users.ResetAccessFailedCountAsync(user);

        var roles = await users.GetRolesAsync(user);
        var role = roles.SingleOrDefault(value => value is MdmsRoles.EnterpriseAdmin or MdmsRoles.ZoneAdmin or MdmsRoles.EndUser);
        if (role is null || roles.Count != 1)
            return null;

        if ((role == MdmsRoles.ZoneAdmin && (user.ZoneId is null || user.CustomerId is not null)) ||
            (role == MdmsRoles.EndUser && user.CustomerId is null) ||
            (role == MdmsRoles.EnterpriseAdmin && (user.ZoneId is not null || user.CustomerId is not null)))
            return null;

        if (user.ZoneId is int zoneId && !await db.Zones.AnyAsync(x => x.Id == zoneId && x.IsActive, cancellationToken)) return null;
        if (user.CustomerId is int customerId && !await db.Customers.AnyAsync(
                x => x.Id == customerId && x.IsActive && x.Zone!.IsActive && (user.ZoneId == null || x.ZoneId == user.ZoneId),
                cancellationToken))
            return null;

        var claims = await users.GetClaimsAsync(user);
        var mustChangePassword = claims.Any(c =>
            string.Equals(c.Type, MdmsUserClaims.MustChangePassword, StringComparison.Ordinal) &&
            string.Equals(c.Value, "true", StringComparison.OrdinalIgnoreCase));

        return new AuthenticatedUser(
            user.Id,
            user.FullName,
            user.Email ?? request.Email.Trim(),
            role,
            user.ZoneId,
            user.CustomerId,
            mustChangePassword);
    }
}
