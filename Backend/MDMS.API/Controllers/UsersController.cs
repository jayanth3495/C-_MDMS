using MDMS.Application;
using MDMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[ApiController]
[Authorize]
[Route("api/users")]
public sealed class UsersController(IManagementService management) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<PageResponse<UserResponse>>> GetAll(int page = 1, int pageSize = 25, string? search = null,
        string? role = null, bool? isActive = null, int? zoneId = null, string? sortBy = null, bool sortDescending = false, CancellationToken cancellationToken = default)
    {
        (page, pageSize) = ApiControllerBase.NormalizePaging(page, pageSize);
        if (User.IsInRole(MdmsRoles.ZoneAdmin)) role = MdmsRoles.EndUser;
        return Ok(await management.GetUsersAsync(page, pageSize, search, role, isActive, zoneId, cancellationToken, sortBy, sortDescending));
    }

    [HttpGet("{id:int}")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<UserResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var result = await management.GetUserAsync(id, cancellationToken);
        if (result.NotFound) return NotFound();
        if (User.IsInRole(MdmsRoles.ZoneAdmin) && result.Value!.Role != MdmsRoles.EndUser) return Forbid();
        return Ok(result.Value);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<UserResponse>> Update(int id, [FromBody] UserUpdateRequest request, CancellationToken cancellationToken)
    {
        var result = await management.UpdateUserAsync(id, request, Actor, null, cancellationToken);
        return result.NotFound ? NotFound() : result.Forbidden ? Forbid() : result.Conflict ? Conflict(new ProblemDetails { Title = result.Error }) :
            result.Error is not null ? BadRequest(new ProblemDetails { Title = result.Error }) : Ok(result.Value);
    }

    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<UserResponse>> SetStatus(int id, SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await management.SetUserActiveAsync(id, request.IsActive, Actor, null,
            User.IsInRole(MdmsRoles.EnterpriseAdmin), cancellationToken);
        return result.NotFound ? NotFound() : result.Forbidden ? Forbid() : result.Error is not null ? BadRequest(new ProblemDetails { Title = result.Error }) : Ok(result.Value);
    }

    [HttpPatch("status/bulk")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
    public async Task<IActionResult> SetBulkStatus(BulkUserStatusRequest request, CancellationToken cancellationToken)
    {
        if (request.UserIds is null || request.UserIds.Length == 0 || request.UserIds.Length > 100)
            return BadRequest(new ProblemDetails { Title = "Provide between 1 and 100 user IDs." });
        var results = new List<object>();
        var updatedCount = 0;
        foreach (var id in request.UserIds.Distinct())
        {
            var result = await management.SetUserActiveAsync(id, request.IsActive, Actor,
                null,
                User.IsInRole(MdmsRoles.EnterpriseAdmin), cancellationToken);
            if (result.Succeeded) updatedCount++;
            results.Add(new { userId = id, succeeded = result.Succeeded, error = result.Error, notFound = result.NotFound, forbidden = result.Forbidden });
        }
        return Ok(new { updatedCount, results });
    }

    [HttpPost("provision-customers")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin)]
    [ProducesResponseType(typeof(BulkCustomerProvisioningResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BulkCustomerProvisioningResult>> ProvisionCustomers(
        ICustomerAccountProvisioningService provisioning,
        IHostEnvironment environment,
        CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
            return NotFound();

        var result = await provisioning.ProvisionActiveCustomersAsync(Actor, cancellationToken);
        return Ok(result);
    }

    private string Actor => User.FindFirst("name")?.Value ?? User.FindFirst("sub")?.Value ?? "unknown";
    private int? ZoneScopeId => int.TryParse(User.FindFirst("zone_id")?.Value, out var id) ? id : null;
}

public sealed record BulkUserStatusRequest(int[] UserIds, bool IsActive);
