using MDMS.Application;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

/// <summary>Read endpoints for service zones.</summary>
[Route("api/zones")]
public sealed class ZonesController(IReadService service) : ApiControllerBase(service)
{
    /// <summary>Lists zones with customer counts.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PageResponse<ZoneResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<ZoneResponse>>> GetAll(int page = 1, int pageSize = 25, CancellationToken cancellationToken = default)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);
        return Ok(await ReadService.GetZonesAsync(page, pageSize, cancellationToken));
    }

    /// <summary>Gets one zone by identifier.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ZoneResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ZoneResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var result = await ReadService.GetZoneAsync(id, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }
}
