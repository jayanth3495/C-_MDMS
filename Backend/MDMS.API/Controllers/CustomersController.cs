using MDMS.Application;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

/// <summary>Read endpoints for customers.</summary>
[Route("api/customers")]
public sealed class CustomersController(IReadService service) : ApiControllerBase(service)
{
    /// <summary>Lists and filters customers.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PageResponse<CustomerResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<CustomerResponse>>> GetAll(int page = 1, int pageSize = 25, int? zoneId = null, string? search = null, CancellationToken cancellationToken = default)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);
        return Ok(await ReadService.GetCustomersAsync(page, pageSize, zoneId, search, cancellationToken));
    }

    /// <summary>Gets one customer by identifier.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(CustomerResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CustomerResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var result = await ReadService.GetCustomerAsync(id, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }
}
