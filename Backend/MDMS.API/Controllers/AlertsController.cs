using MDMS.Application;
using MDMS.Domain;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

/// <summary>Read endpoints for monitoring alerts.</summary>
[Route("api/alerts")]
public sealed class AlertsController(IReadService service) : ApiControllerBase(service)
{
    /// <summary>Lists alerts with optional zone and status filters.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PageResponse<AlertResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<AlertResponse>>> GetAll(int page = 1, int pageSize = 25, int? zoneId = null, AlertStatus? status = null, CancellationToken cancellationToken = default)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);
        return Ok(await ReadService.GetAlertsAsync(page, pageSize, zoneId, status, cancellationToken));
    }
}
