using MDMS.Application;
using MDMS.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using MDMS.Infrastructure.Identity;

namespace MDMS.API.Controllers;

/// <summary>Read endpoints for monitoring alerts.</summary>
[Route("api/alerts")]
public sealed class AlertsController(IReadService service) : ApiControllerBase(service)
{
    /// <summary>Lists alerts with optional zone and status filters.</summary>
    [HttpGet]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
    [ProducesResponseType(typeof(PageResponse<AlertResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<AlertResponse>>> GetAll(int page = 1, int pageSize = 25, int? zoneId = null, AlertStatus? status = null, AlertSeverity? severity = null, int? meterId = null, string? search = null, DateTimeOffset? from = null, DateTimeOffset? to = null, string? sortBy = null, bool sortDescending = false, CancellationToken cancellationToken = default)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);
        if (IsZoneAdmin && zoneId is null) zoneId = ZoneScopeId;
        if (IsZoneAdmin && ZoneScopeId is int scopedZone) zoneId = scopedZone;
        if (from.HasValue && to.HasValue && to < from) return BadRequest(new ProblemDetails { Title = "The date range is invalid." });
        return Ok(await ReadService.GetAlertsAsync(page, pageSize, zoneId, status, cancellationToken, severity, meterId, search, from, to, sortBy, sortDescending));
    }
}
