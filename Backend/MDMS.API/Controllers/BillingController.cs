using MDMS.Application;
using MDMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/billing")]
[Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
public sealed class BillingController(
    IReadService readService,
    IBillingService billingService) : ApiControllerBase(readService)
{
    [HttpPost("generate")]
    [ProducesResponseType(typeof(GeneratedBillResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Generate(
        [FromBody] GenerateBillRequest request,
        CancellationToken cancellationToken)
    {
        var meter = await ReadService.GetMeterAsync(request.MeterId, cancellationToken);
        if (meter is null) return NotFound();
        var zoneScopeId = IsZoneAdmin ? ZoneScopeId : null;
        if (IsZoneAdmin && (zoneScopeId is null || meter.ZoneId != zoneScopeId))
            return Forbid();
        if (!IsZoneAdmin && !IsEnterpriseAdmin)
            return Forbid();

        var result = await billingService.GenerateBillAsync(
            request.MeterId,
            request.PeriodStart,
            request.PeriodEnd,
            zoneScopeId,
            cancellationToken);

        if (result.NotFound) return NotFound();
        if (result.Conflict) return Conflict(new ProblemDetails { Title = result.Error });
        if (result.Forbidden) return Forbid();
        if (result.Value is null)
            return BadRequest(new ProblemDetails { Title = result.Error ?? "The bill could not be generated." });

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }
}
