using MDMS.Application;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace MDMS.API.Controllers;

[ApiController]
[Authorize]
[Produces("application/json")]
public abstract class ApiControllerBase(IReadService readService) : ControllerBase
{
    protected IReadService ReadService { get; } = readService;
    protected int? ZoneScopeId => ReadIntClaim("zone_id");
    protected int? CustomerScopeId => ReadIntClaim("customer_id");
    protected bool IsEnterpriseAdmin => User.IsInRole(MDMS.Infrastructure.Identity.MdmsRoles.EnterpriseAdmin);
    protected bool IsZoneAdmin => User.IsInRole(MDMS.Infrastructure.Identity.MdmsRoles.ZoneAdmin);
    protected bool IsEndUser => User.IsInRole(MDMS.Infrastructure.Identity.MdmsRoles.EndUser);
    protected int? CurrentUserId => ReadIntClaim("sub");

    private int? ReadIntClaim(string claimName) =>
        int.TryParse(User.FindFirst(claimName)?.Value, System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out var id) ? id : null;

    public static (int Page, int PageSize) NormalizePaging(int page, int pageSize) =>
        (Math.Max(1, page), Math.Clamp(pageSize, 1, 100));
}
