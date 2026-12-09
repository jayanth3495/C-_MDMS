using MDMS.Application;
using MDMS.Domain;
using MDMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/alerts")]
public sealed class AlertsController(IReadService service, IHighConsumptionAlertService highConsumptionAlerts) : ApiControllerBase(service)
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
        AlertType? type = null,
        CancellationToken cancellationToken = default)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);
        int? customerId = null;
        if (IsEndUser)
        {
            if (CustomerScopeId is not int customerScopeId) return Forbid();
            customerId = customerScopeId;
            zoneId = null;
        }
        else if (IsZoneAdmin)
        {
            if (ZoneScopeId is not int zoneScopeId) return Forbid();
            zoneId = zoneScopeId;
        }
        else if (!IsEnterpriseAdmin)
        {
            return Forbid();
        }

        if (from.HasValue && to.HasValue && to < from)
            return BadRequest(new ProblemDetails { Title = "The date range is invalid." });

        return Ok(await ReadService.GetAlertsAsync(
            page, pageSize, zoneId, status, cancellationToken,
            severity, meterId, search, from, to, sortBy, sortDescending, customerId, type));
    }

    [HttpPost("high-consumption/evaluate")]
    [Authorize(Roles = MdmsRoles.All)]
    [ProducesResponseType(typeof(HighConsumptionEvaluationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> EvaluateHighConsumption(
        [FromBody] EvaluateHighConsumptionRequest request,
        CancellationToken cancellationToken)
    {
        int? customerScopeId = null;
        int? zoneScopeId = null;
        if (IsEndUser)
        {
            customerScopeId = CustomerScopeId;
            if (customerScopeId is null) return Forbid();
        }
        else if (IsZoneAdmin)
        {
            zoneScopeId = ZoneScopeId;
            if (zoneScopeId is null) return Forbid();
        }

        var result = await highConsumptionAlerts.EvaluateAsync(request, customerScopeId, zoneScopeId, cancellationToken);
        if (result.NotFound) return NotFound();
        if (result.Forbidden) return Forbid();
        if (result.Value is null)
            return BadRequest(new ProblemDetails { Title = result.Error ?? "The alert evaluation could not be completed." });
        return Ok(result.Value);
    }
}
