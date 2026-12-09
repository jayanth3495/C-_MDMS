using MDMS.Application;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using MDMS.Infrastructure.Identity;
using MDMS.Domain;
using MDMS.API.Services;

namespace MDMS.API.Controllers;

/// <summary>Read endpoints for meters and meter readings.</summary>
[Route("api/meters")]
public sealed class MetersController(IReadService service, IManagementService management) : ApiControllerBase(service)
{
    /// <summary>Lists meters, optionally filtered by customer or zone.</summary>
    [HttpGet]
    [Authorize(Roles = MdmsRoles.All)]
    [ProducesResponseType(typeof(PageResponse<MeterResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<MeterResponse>>> GetAll(int page = 1, int pageSize = 25, int? customerId = null, int? zoneId = null, string? search = null, MeterStatus? status = null, string? sortBy = null, bool sortDescending = false, CancellationToken cancellationToken = default)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);
        if (IsEndUser)
        {
            if (CustomerScopeId is not int scopeCustomerId) return Forbid();
            customerId = scopeCustomerId;
        }
        if (IsZoneAdmin)
        {
            if (ZoneScopeId is not int scopedZone) return Forbid();
            zoneId = scopedZone;
        }
        return Ok(await ReadService.GetMetersAsync(page, pageSize, customerId, zoneId, cancellationToken, search, status, sortBy, sortDescending));
    }

    /// <summary>Gets one meter by identifier.</summary>
    [HttpGet("{id:int}")]
    [Authorize(Roles = MdmsRoles.All)]
    [ProducesResponseType(typeof(MeterResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MeterResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var result = await ReadService.GetMeterAsync(id, cancellationToken);
        if (result is not null && IsEndUser && CustomerScopeId != result.CustomerId)
            return Forbid();
        if (result is not null && IsZoneAdmin && ZoneScopeId != result.ZoneId)
            return Forbid();
        return result is null ? NotFound() : Ok(result);
    }

    /// <summary>Lists readings for a meter.</summary>
    [HttpGet("{id:int}/readings")]
    [Authorize(Roles = MdmsRoles.All)]
    [ProducesResponseType(typeof(PageResponse<MeterReadingResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PageResponse<MeterReadingResponse>>> GetReadings(int id, int page = 1, int pageSize = 25, DateOnly? from = null, DateOnly? to = null, CancellationToken cancellationToken = default)
    {
        if (!MeterReadingsController.TryResolveRange(from, to, out var fromUtc, out var toExclusiveUtc))
            return BadRequest(new ProblemDetails { Title = MeterReadingsController.InvalidRangeMessage });
        var meter = await ReadService.GetMeterAsync(id, cancellationToken);
        if (meter is null)
            return NotFound();
        if (IsEndUser && CustomerScopeId != meter.CustomerId)
            return Forbid();
        if (IsZoneAdmin && ZoneScopeId != meter.ZoneId)
            return Forbid();
        (page, pageSize) = NormalizePaging(page, pageSize);
        return Ok(await ReadService.GetReadingsAsync(page, pageSize, id, null, cancellationToken, fromUtc, toExclusiveUtc));
    }

    [HttpPost]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<MeterResponse>> Create([FromBody] MeterWriteRequest request, CancellationToken cancellationToken)
    {
        var customer = await ReadService.GetCustomerAsync(request.CustomerId, cancellationToken);
        if (customer is null) return NotFound();
        if (IsZoneAdmin && customer.ZoneId != ZoneScopeId) return Forbid();
        var result = await management.CreateMeterAsync(request, Actor, cancellationToken);
        return result.NotFound ? NotFound(new ProblemDetails { Title = result.Error }) :
            result.Conflict ? Conflict(new ProblemDetails { Title = result.Error }) :
            result.Succeeded ? CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value) : BadRequest(new ProblemDetails { Title = result.Error });
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<MeterResponse>> Update(int id, [FromBody] MeterWriteRequest request, CancellationToken cancellationToken)
    {
        var existing = await ReadService.GetMeterAsync(id, cancellationToken);
        if (existing is null) return NotFound();
        if (IsZoneAdmin && ZoneScopeId != existing.ZoneId) return Forbid();
        var customer = await ReadService.GetCustomerAsync(request.CustomerId, cancellationToken);
        if (customer is null) return NotFound();
        if (IsZoneAdmin && customer.ZoneId != ZoneScopeId) return Forbid();
        var result = await management.UpdateMeterAsync(id, request, Actor, cancellationToken);
        return result.NotFound ? NotFound(new ProblemDetails { Title = result.Error }) :
            result.Conflict ? Conflict(new ProblemDetails { Title = result.Error }) :
            result.Succeeded ? Ok(result.Value) : BadRequest(new ProblemDetails { Title = result.Error });
    }

    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<MeterResponse>> SetStatus(int id, MeterStatusRequest request, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(request.Status)) return BadRequest(new ProblemDetails { Title = "Invalid meter status." });
        var existing = await ReadService.GetMeterAsync(id, cancellationToken);
        if (existing is null) return NotFound();
        if (IsZoneAdmin && ZoneScopeId != existing.ZoneId) return Forbid();
        var result = await management.SetMeterStatusAsync(id, request.Status, Actor, cancellationToken);
        return result.NotFound ? NotFound() : Ok(result.Value);
    }

    private string Actor => User.FindFirst("name")?.Value ?? User.FindFirst("sub")?.Value ?? "unknown";
}

/// <summary>Read endpoints for meter readings across meters.</summary>
[ApiController]
[Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.EndUser)]
[Route("api/readings")]
[Produces("application/json")]
public sealed class MeterReadingsController(IReadService service) : ControllerBase
{
    public const string InvalidRangeMessage = "The date range is invalid. The end date must be on or after the start date.";

    /// <summary>
    /// Converts optional inclusive India calendar dates to a UTC half-open interval.
    /// Returns false when both dates are supplied and the end precedes the start.
    /// </summary>
    public static bool TryResolveRange(DateOnly? from, DateOnly? to, out DateTimeOffset? fromUtc, out DateTimeOffset? toExclusiveUtc)
    {
        fromUtc = null;
        toExclusiveUtc = null;
        if (from.HasValue && to.HasValue && to.Value < from.Value || from == DateOnly.MaxValue || to == DateOnly.MaxValue) return false;
        if (from.HasValue) fromUtc = MDMS.API.Services.IndiaCalendar.ToUtcRange(from.Value, from.Value).StartUtc;
        if (to.HasValue) toExclusiveUtc = MDMS.API.Services.IndiaCalendar.ToUtcRange(to.Value, to.Value).EndExclusiveUtc;
        return true;
    }

    /// <summary>Lists meter readings with optional meter, customer and inclusive date (IST) filters.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PageResponse<MeterReadingResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PageResponse<MeterReadingResponse>>> GetAll(int page = 1, int pageSize = 25, int? meterId = null, int? customerId = null, DateOnly? from = null, DateOnly? to = null, CancellationToken cancellationToken = default)
    {
        if (!TryResolveRange(from, to, out var fromUtc, out var toExclusiveUtc))
            return BadRequest(new ProblemDetails { Title = InvalidRangeMessage });
        (page, pageSize) = ApiControllerBase.NormalizePaging(page, pageSize);
        if (User.IsInRole(MdmsRoles.EndUser))
        {
            if (!int.TryParse(User.FindFirst("customer_id")?.Value, out var scopeCustomerId)) return Forbid();
            customerId = scopeCustomerId;
            if (meterId.HasValue)
            {
                var meter = await service.GetMeterAsync(meterId.Value, cancellationToken);
                if (meter is null) return NotFound();
                if (meter.CustomerId != scopeCustomerId) return Forbid();
            }
        }
        return Ok(await service.GetReadingsAsync(page, pageSize, meterId, customerId, cancellationToken, fromUtc, toExclusiveUtc));
    }
}

public sealed record MeterStatusRequest(MDMS.Domain.MeterStatus Status);
