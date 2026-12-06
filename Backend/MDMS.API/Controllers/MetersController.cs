using MDMS.Application;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

/// <summary>Read endpoints for meters and meter readings.</summary>
[Route("api/meters")]
public sealed class MetersController(IReadService service) : ApiControllerBase(service)
{
    /// <summary>Lists meters, optionally filtered by customer or zone.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PageResponse<MeterResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<MeterResponse>>> GetAll(int page = 1, int pageSize = 25, int? customerId = null, int? zoneId = null, CancellationToken cancellationToken = default)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);
        return Ok(await ReadService.GetMetersAsync(page, pageSize, customerId, zoneId, cancellationToken));
    }

    /// <summary>Gets one meter by identifier.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(MeterResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MeterResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var result = await ReadService.GetMeterAsync(id, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    /// <summary>Lists readings for a meter.</summary>
    [HttpGet("{id:int}/readings")]
    [ProducesResponseType(typeof(PageResponse<MeterReadingResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<MeterReadingResponse>>> GetReadings(int id, int page = 1, int pageSize = 25, CancellationToken cancellationToken = default)
    {
        if (await ReadService.GetMeterAsync(id, cancellationToken) is null)
            return NotFound();
        (page, pageSize) = NormalizePaging(page, pageSize);
        return Ok(await ReadService.GetReadingsAsync(page, pageSize, id, null, cancellationToken));
    }
}

/// <summary>Read endpoints for meter readings across meters.</summary>
[ApiController]
[Route("api/readings")]
[Produces("application/json")]
public sealed class MeterReadingsController(IReadService service) : ControllerBase
{
    /// <summary>Lists meter readings with optional meter or customer filter.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PageResponse<MeterReadingResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<MeterReadingResponse>>> GetAll(int page = 1, int pageSize = 25, int? meterId = null, int? customerId = null, CancellationToken cancellationToken = default)
    {
        (page, pageSize) = ApiControllerBase.NormalizePaging(page, pageSize);
        return Ok(await service.GetReadingsAsync(page, pageSize, meterId, customerId, cancellationToken));
    }
}
