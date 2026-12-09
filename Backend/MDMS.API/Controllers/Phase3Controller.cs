using MDMS.Application;
using MDMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api")]
public sealed class Phase3Controller(IReadService readService, IPhase3Service service) : ApiControllerBase(readService)
{
    // POST api/billing/generate is served by BillingController (Enterprise Admin + zone-scoped Zone Admin).

    [HttpGet("bills/zone")]
    [Authorize(Roles = MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<IReadOnlyList<BillResponse>>> GetZoneBills(CancellationToken ct)
    {
        if (ZoneScopeId is not int zoneId) return Forbid();
        return Ok(await service.GetZoneBillsAsync(zoneId, ct));
    }

    // End-user payments stay on api/bills/{billId}/payments (PaymentsController); the zone-admin
    // variants live under api/bills/zone/... so the two controllers never share a route template.
    [HttpPost("bills/zone/{id:int}/payments/mock")]
    [Authorize(Roles = MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<PaymentResponse>> MockPayment(int id, [FromBody] MDMS.Application.MockPaymentRequest request, CancellationToken ct)
    {
        if (ZoneScopeId is not int zoneId) return Forbid();
        var result = await service.MockPaymentAsync(zoneId, id, request, ct);
        return PaymentResult(result);
    }

    [HttpGet("bills/zone/{id:int}/payments")]
    [Authorize(Roles = MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<IReadOnlyList<PaymentResponse>>> GetPayments(int id, CancellationToken ct)
    {
        if (ZoneScopeId is not int zoneId) return Forbid();
        var result = await service.GetPaymentHistoryAsync(zoneId, id, ct);
        return Ok(result);
    }

    [HttpPost("alerts/evaluate")]
    [Authorize(Roles = MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<AlertResponse>> EvaluateAlert([FromBody] EvaluateAlertRequest request, CancellationToken ct)
    {
        if (ZoneScopeId is not int zoneId) return Forbid();
        var result = await service.EvaluateAlertAsync(zoneId, request, ct);
        return result.Forbidden ? Forbid() : result.NotFound ? NotFound(new ProblemDetails { Title = result.Error }) :
            result.Conflict ? Conflict(new ProblemDetails { Title = result.Error }) :
            result.Succeeded ? Ok(result.Value) : Ok(new { created = false, message = result.Error });
    }

    [HttpGet("alerts/zone")]
    [Authorize(Roles = MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<IReadOnlyList<AlertResponse>>> GetZoneAlerts(CancellationToken ct)
    {
        if (ZoneScopeId is not int zoneId) return Forbid();
        return Ok(await service.GetZoneAlertsAsync(zoneId, ct));
    }

    [HttpPost("meter-commands/bulk")]
    [Authorize(Roles = MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<BulkCommandRequestResponse>> CreateBulk([FromBody] BulkCommandRequestDto request, CancellationToken ct)
    {
        if (ZoneScopeId is not int zoneId || CurrentUserId is not int userId) return Forbid();
        var result = await service.CreateBulkCommandsAsync(zoneId, userId, request, ct);
        return result.Forbidden ? Forbid() : result.NotFound ? NotFound(new ProblemDetails { Title = result.Error }) :
            result.Succeeded ? Ok(result.Value) : BadRequest(new ProblemDetails { Title = result.Error });
    }

    [HttpGet("meter-commands/{requestId:guid}")]
    [Authorize(Roles = MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<BulkCommandRequestResponse>> GetBulk(Guid requestId, CancellationToken ct)
    {
        if (ZoneScopeId is not int zoneId) return Forbid();
        var result = await service.GetBulkRequestAsync(zoneId, requestId, ct);
        return result.Succeeded ? Ok(result.Value) : NotFound(new ProblemDetails { Title = result.Error });
    }

    [HttpGet("meter-commands/{requestId:guid}/commands")]
    [Authorize(Roles = MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<IReadOnlyList<BulkCommandItemResponse>>> GetBulkCommands(Guid requestId, CancellationToken ct)
    {
        if (ZoneScopeId is not int zoneId) return Forbid();
        var result = await service.GetBulkCommandsAsync(zoneId, requestId, ct);
        return result.Succeeded ? Ok(result.Value) : NotFound(new ProblemDetails { Title = result.Error });
    }

    [HttpGet("dashboards/zone-phase3")]
    [Authorize(Roles = MdmsRoles.ZoneAdmin)]
    public async Task<ActionResult<Phase3ZoneDashboardResponse>> GetPhase3Dashboard(DateTimeOffset? periodStart, DateTimeOffset? periodEnd, CancellationToken ct)
    {
        if (ZoneScopeId is not int zoneId) return Forbid();
        var end = periodEnd ?? DateTimeOffset.UtcNow;
        var start = periodStart ?? end.AddMonths(-1);
        return Ok(await service.GetZoneDashboardAsync(zoneId, start, end, ct));
    }

    private ActionResult<PaymentResponse> PaymentResult(ServiceResult<PaymentResponse> result) =>
        result.Forbidden ? Forbid() : result.NotFound ? NotFound(new ProblemDetails { Title = result.Error }) :
        result.Conflict ? Conflict(new ProblemDetails { Title = result.Error }) :
        result.Succeeded ? Ok(result.Value) : BadRequest(new ProblemDetails { Title = result.Error });
}
