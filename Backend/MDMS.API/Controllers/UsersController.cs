using MDMS.Application;
using MDMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/users")]
public sealed class UsersController(IReadService readService, IManagementService management) : ApiControllerBase(readService)
{
    [HttpGet]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<PageResponse<UserResponse>>> GetAll(
        int page = 1,
        int pageSize = 25,
        string? search = null,
        string? role = null,
        bool? isActive = null,
        int? zoneId = null,
        string? sortBy = null,
        bool sortDescending = false,
        CancellationToken cancellationToken = default)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);
        if (IsZoneAdmin)
        {
            if (ZoneScopeId is not int scopeId) return Forbid();
            zoneId = scopeId;
            role = MdmsRoles.EndUser;
        }
        return Ok(await management.GetUsersAsync(page, pageSize, search, role, isActive, zoneId,
            cancellationToken, sortBy, sortDescending));
    }

    [HttpGet("{id:int}")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<UserResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var result = await management.GetUserAsync(id, cancellationToken);
        if (result.NotFound) return NotFound();
        if (result.Value is null) return BadRequest(new ProblemDetails { Title = result.Error });
        if (IsZoneAdmin && (ZoneScopeId != result.Value.ZoneId || result.Value.Role != MdmsRoles.EndUser))
            return Forbid();
        return Ok(result.Value);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<UserResponse>> Update(int id, [FromBody] UserUpdateRequest request, CancellationToken cancellationToken)
    {
        var result = await management.UpdateUserAsync(id, request, Actor, IsZoneAdmin ? ZoneScopeId : null, cancellationToken);
        return result.NotFound ? NotFound() : result.Forbidden ? Forbid() : result.Conflict ? Conflict(new ProblemDetails { Title = result.Error }) :
            result.Error is not null ? BadRequest(new ProblemDetails { Title = result.Error }) : Ok(result.Value);
    }

    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<UserResponse>> SetStatus(int id, SetActiveRequest request, CancellationToken cancellationToken)
    {
        if (IsZoneAdmin && ZoneScopeId is null) return Forbid();
        var result = await management.SetUserActiveAsync(id, request.IsActive, Actor, IsZoneAdmin ? ZoneScopeId : null,
            IsEnterpriseAdmin, cancellationToken);
        return result.NotFound ? NotFound() : result.Forbidden ? Forbid() : result.Error is not null ? BadRequest(new ProblemDetails { Title = result.Error }) : Ok(result.Value);
    }

    [HttpPatch("status/bulk")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
    public async Task<IActionResult> SetBulkStatus(BulkUserStatusRequest request, CancellationToken cancellationToken)
    {
        if (request.UserIds is null || request.UserIds.Length == 0 || request.UserIds.Length > 100)
            return BadRequest(new ProblemDetails { Title = "Provide between 1 and 100 user IDs." });
        if (IsZoneAdmin && ZoneScopeId is null) return Forbid();

        var results = new List<object>();
        var updatedCount = 0;
        foreach (var id in request.UserIds.Distinct())
        {
            var result = await management.SetUserActiveAsync(id, request.IsActive, Actor,
                IsZoneAdmin ? ZoneScopeId : null, IsEnterpriseAdmin, cancellationToken);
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
}

public sealed record BulkUserStatusRequest(int[] UserIds, bool IsActive);
