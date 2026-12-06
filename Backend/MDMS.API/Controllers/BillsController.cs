using MDMS.Application;
using MDMS.Domain;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

/// <summary>Read endpoints for customer bills.</summary>
[Route("api/bills")]
public sealed class BillsController(IReadService service) : ApiControllerBase(service)
{
    /// <summary>Lists bills with optional customer, zone, and status filters.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PageResponse<BillResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<BillResponse>>> GetAll(int page = 1, int pageSize = 25, int? customerId = null, int? zoneId = null, BillStatus? status = null, CancellationToken cancellationToken = default)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);
        return Ok(await ReadService.GetBillsAsync(page, pageSize, customerId, zoneId, status, cancellationToken));
    }

    /// <summary>Gets one bill by identifier.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(BillResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BillResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var result = await ReadService.GetBillAsync(id, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    /// <summary>Gets the daily consumption and cost breakdown for a bill.</summary>
    [HttpGet("{id:int}/days")]
    [ProducesResponseType(typeof(IReadOnlyList<BillDayResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<BillDayResponse>>> GetDays(int id, CancellationToken cancellationToken)
    {
        if (await ReadService.GetBillAsync(id, cancellationToken) is null)
            return NotFound();
        return Ok(await ReadService.GetBillDaysAsync(id, cancellationToken));
    }
}
