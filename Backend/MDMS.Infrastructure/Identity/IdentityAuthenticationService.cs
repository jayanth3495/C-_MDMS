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

        if ((role == MdmsRoles.ZoneAdmin && user.ZoneId is null) ||
            (role == MdmsRoles.EndUser && user.CustomerId is null) ||
            (role != MdmsRoles.ZoneAdmin && user.ZoneId is not null) ||
            (role != MdmsRoles.EndUser && user.CustomerId is not null))
            return null;

        if (user.ZoneId is int zoneId && !await db.Zones.AnyAsync(x => x.Id == zoneId && x.IsActive, cancellationToken)) return null;
        if (user.CustomerId is int customerId && !await db.Customers.AnyAsync(x => x.Id == customerId && x.IsActive && x.Zone!.IsActive, cancellationToken)) return null;

        return new AuthenticatedUser(user.Id, user.FullName, user.Email ?? request.Email.Trim(), role, user.ZoneId, user.CustomerId);
    }
}
