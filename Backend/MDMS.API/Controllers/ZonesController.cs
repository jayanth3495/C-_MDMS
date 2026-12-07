using MDMS.Application;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using MDMS.Infrastructure.Identity;

namespace MDMS.API.Controllers;

/// <summary>Read endpoints for service zones.</summary>
public sealed record SetActiveRequest(bool IsActive);

[Route("api/zones")]
public sealed class ZonesController(IReadService service, IManagementService management, IAccountWorkflowService workflows, IConfiguration configuration, ILogger<ZonesController> logger) : ApiControllerBase(service)
{
    /// <summary>Lists zones with customer counts.</summary>
    [HttpGet]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
    [ProducesResponseType(typeof(PageResponse<ZoneResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<ZoneResponse>>> GetAll(int page = 1, int pageSize = 25, string? search = null, bool? isActive = null, string? sortBy = null, bool sortDescending = false, CancellationToken cancellationToken = default)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);
        return Ok(await ReadService.GetZonesAsync(page, pageSize, cancellationToken, search, isActive, sortBy, sortDescending));
    }

    /// <summary>Gets one zone by identifier.</summary>
    [HttpGet("{id:int}")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
    [ProducesResponseType(typeof(ZoneResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ZoneResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var result = await ReadService.GetZoneAsync(id, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin)]
    public async Task<ActionResult<ZoneResponse>> Create([FromBody] ZoneWriteRequest request, CancellationToken cancellationToken)
    {
        var result = await management.CreateZoneAsync(request, Actor, cancellationToken);
        return result.Conflict ? Conflict(new ProblemDetails { Title = result.Error }) :
            result.Succeeded ? CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value) : BadRequest(new ProblemDetails { Title = result.Error });
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin)]
    public async Task<ActionResult<ZoneResponse>> Update(int id, [FromBody] ZoneWriteRequest request, CancellationToken cancellationToken)
    {
        var result = await management.UpdateZoneAsync(id, request, Actor, cancellationToken);
        return result.NotFound ? NotFound() : result.Conflict ? Conflict(new ProblemDetails { Title = result.Error }) :
            result.Succeeded ? Ok(result.Value) : BadRequest(new ProblemDetails { Title = result.Error });
    }

    [HttpGet("{id:int}/deactivation-impact")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin)]
    public async Task<IActionResult> DeactivationImpact(int id, CancellationToken cancellationToken)
    {
        var result = await management.GetZoneDeactivationImpactAsync(id, cancellationToken);
        return result.NotFound ? NotFound() : Ok(new { zoneId = id, activeMeterCount = result.Value });
    }

    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin)]
    public async Task<ActionResult<ZoneResponse>> SetStatus(int id, SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await management.SetZoneActiveAsync(id, request.IsActive, Actor, cancellationToken);
        return result.NotFound ? NotFound() : Ok(result.Value);
    }

    [HttpPost("{id:int}/administrators")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin)]
    public async Task<IActionResult> CreateZoneAdmin(int id, [FromBody] ZoneAdminWriteRequest request, CancellationToken cancellationToken)
    {
        if (id != request.ZoneId) return BadRequest(new ProblemDetails { Title = "The account zone must match the route zone." });
        var result = await management.CreateZoneAdminAsync(request, Actor, cancellationToken);
        if (result.NotFound) return NotFound(new ProblemDetails { Title = result.Error });
        if (result.Conflict) return Conflict(new ProblemDetails { Title = result.Error });
        if (!result.Succeeded) return BadRequest(new ProblemDetails { Title = result.Error });

        var setupEmailSent = false;
        var baseUrl = configuration["Frontend:BaseUrl"];
        if (!string.IsNullOrWhiteSpace(baseUrl))
        {
            try { setupEmailSent = await workflows.SendAccountSetupAsync(result.Value!.UserId, baseUrl, cancellationToken); }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(exception, "Zone Admin account was created but the setup email was not sent.");
            }
        }

        return CreatedAtAction(nameof(GetById), new { id }, new { result.Value, setupEmailSent });
    }

    private string Actor => User.FindFirst("name")?.Value ?? User.FindFirst("sub")?.Value ?? "unknown";
}
