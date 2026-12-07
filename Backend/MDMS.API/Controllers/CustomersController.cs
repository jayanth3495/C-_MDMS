using MDMS.Application;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using MDMS.Infrastructure.Identity;
using Microsoft.Extensions.Logging;

namespace MDMS.API.Controllers;

/// <summary>Read endpoints for customers.</summary>
[Route("api/customers")]
public sealed class CustomersController(IReadService service, IManagementService management, IAccountWorkflowService workflows,
    IConfiguration configuration, ILogger<CustomersController> logger) : ApiControllerBase(service)
{
    /// <summary>Lists and filters customers.</summary>
    [HttpGet]
    [Authorize(Roles = MdmsRoles.All)]
    [ProducesResponseType(typeof(PageResponse<CustomerResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<CustomerResponse>>> GetAll(int page = 1, int pageSize = 25, int? zoneId = null, string? search = null, bool? isActive = null, string? sortBy = null, bool sortDescending = false, CancellationToken cancellationToken = default)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);
        if (IsEndUser)
        {
            if (CustomerScopeId is not int customerId) return Forbid();
            var customer = await ReadService.GetCustomerAsync(customerId, cancellationToken);
            return Ok(new PageResponse<CustomerResponse>(customer is null ? [] : [customer], 1, pageSize, customer is null ? 0 : 1));
        }
        if (IsZoneAdmin && zoneId is null) zoneId = ZoneScopeId;
        return Ok(await ReadService.GetCustomersAsync(page, pageSize, zoneId, search, cancellationToken, isActive, sortBy, sortDescending));
    }

    /// <summary>Gets one customer by identifier.</summary>
    [HttpGet("{id:int}")]
    [Authorize(Roles = MdmsRoles.All)]
    [ProducesResponseType(typeof(CustomerResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CustomerResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var result = await ReadService.GetCustomerAsync(id, cancellationToken);
        if (result is not null && IsEndUser && CustomerScopeId != id)
            return Forbid();
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost]
    [Authorize(Roles = MdmsRoles.ZoneAdmin)]
    public async Task<IActionResult> Create([FromBody] CustomerWriteRequest request, CancellationToken cancellationToken)
    {
        var zoneId = request.ZoneId;
        var result = await management.CreateCustomerAsync(request with { ZoneId = zoneId }, Actor, cancellationToken);
        if (result.NotFound) return NotFound(new ProblemDetails { Title = result.Error });
        if (result.Conflict) return Conflict(new ProblemDetails { Title = result.Error });
        if (!result.Succeeded) return BadRequest(new ProblemDetails { Title = result.Error });
        var setupEmailSent = await TrySendSetupAsync(result.Value!.UserId, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = result.Value.Customer.Id }, new { customer = result.Value.Customer, setupEmailSent });
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<CustomerResponse>> Update(int id, [FromBody] CustomerWriteRequest request, CancellationToken cancellationToken)
    {
        var existing = await ReadService.GetCustomerAsync(id, cancellationToken);
        if (existing is null) return NotFound();
        var result = await management.UpdateCustomerAsync(id, request with { ZoneId = existing.ZoneId }, Actor, cancellationToken);
        return result.NotFound ? NotFound() : result.Conflict ? Conflict(new ProblemDetails { Title = result.Error }) :
            result.Succeeded ? Ok(result.Value) : BadRequest(new ProblemDetails { Title = result.Error });
    }

    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<CustomerResponse>> SetStatus(int id, SetActiveRequest request, CancellationToken cancellationToken)
    {
        var existing = await ReadService.GetCustomerAsync(id, cancellationToken);
        if (existing is null) return NotFound();
        var result = await management.SetCustomerActiveAsync(id, request.IsActive, Actor, cancellationToken);
        return result.NotFound ? NotFound() : Ok(result.Value);
    }

    private async Task<bool> TrySendSetupAsync(int userId, CancellationToken cancellationToken)
    {
        var baseUrl = configuration["Frontend:BaseUrl"];
        if (string.IsNullOrWhiteSpace(baseUrl)) return false;
        try { return await workflows.SendAccountSetupAsync(userId, baseUrl, cancellationToken); }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Customer account was created but the setup email was not sent.");
            return false;
        }
    }

    private string Actor => User.FindFirst("name")?.Value ?? User.FindFirst("sub")?.Value ?? "unknown";
}
