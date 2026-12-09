using MDMS.Application;
using MDMS.Domain;
using MDMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/alerts")]
public sealed class AlertsController(IReadService readService, IPhase3Service phase3Service) : ApiControllerBase(readService)
{
    [HttpGet]
    [Authorize(Roles = MdmsRoles.All)]
    [ProducesResponseType(typeof(PageResponse<AlertResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<AlertResponse>>> GetAll(
        int page = 1,
        int pageSize = 25,
        int? zoneId = null,
        AlertStatus? status = null,
        AlertSeverity? severity = null,
        int? meterId = null,
        string? search = null,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        string? sortBy = null,
        bool sortDescending = false,
        CancellationToken cancellationToken = default)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);
        int? customerId = null;
        if (IsEndUser)
        {
            customerId = CustomerScopeId;
            if (customerId is null) return Forbid();
            zoneId = null;
        }
        else if (IsZoneAdmin)
        {
            zoneId = ZoneScopeId;
            if (zoneId is null) return Forbid();
        }
        else if (!IsEnterpriseAdmin)
        {
            return Forbid();
        }

        if (from.HasValue && to.HasValue && to < from)
            return BadRequest(new ProblemDetails { Title = "The date range is invalid." });

        return Ok(await ReadService.GetAlertsAsync(page, pageSize, zoneId, status, cancellationToken,
            severity, meterId, search, from, to, sortBy, sortDescending, customerId));
    }

    [HttpPost("high-consumption/evaluate")]
    [Authorize(Roles = MdmsRoles.All)]
    [ProducesResponseType(typeof(AlertResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> EvaluateHighConsumption(
        [FromBody] EvaluateAlertRequest request,
        CancellationToken cancellationToken)
    {
        if (request.PeriodEnd <= request.PeriodStart)
            return BadRequest(new ProblemDetails { Title = "The evaluation period is invalid." });

        ServiceResult<AlertResponse> result;
        if (IsEndUser)
        {
            if (CustomerScopeId is not int customerId) return Forbid();
            result = await phase3Service.EvaluateCustomerAlertAsync(customerId, request, cancellationToken);
        }
        else if (IsZoneAdmin)
        {
            if (ZoneScopeId is not int zoneId) return Forbid();
            result = await phase3Service.EvaluateAlertAsync(zoneId, request, cancellationToken);
        }
        else if (IsEnterpriseAdmin)
        {
            var meter = await ReadService.GetMeterAsync(request.MeterId, cancellationToken);
            if (meter is null) return NotFound();
            result = await phase3Service.EvaluateAlertAsync(meter.ZoneId, request, cancellationToken);
        }
        else
        {
            return Forbid();
        }

        if (result.NotFound) return NotFound(new ProblemDetails { Title = result.Error });
        if (result.Forbidden) return Forbid();
        if (result.Value is not null) return Ok(result.Value);
        return Ok(new { created = false, message = result.Error });
    }
}
