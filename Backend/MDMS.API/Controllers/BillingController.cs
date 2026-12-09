using MDMS.Application;
using MDMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/billing")]
[Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
public sealed class BillingController(IReadService readService, IPhase3Service phase3Service) : ApiControllerBase(readService)
{
    [HttpPost("generate")]
    [ProducesResponseType(typeof(BillResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Generate([FromBody] GenerateBillRequest request, CancellationToken cancellationToken)
    {
        var meter = await ReadService.GetMeterAsync(request.MeterId, cancellationToken);
        if (meter is null) return NotFound();
        if (IsZoneAdmin && (ZoneScopeId is not int scopeId || meter.ZoneId != scopeId))
            return Forbid();
        if (!IsZoneAdmin && !IsEnterpriseAdmin)
            return Forbid();

        var result = await phase3Service.GenerateBillAsync(meter.ZoneId, request, cancellationToken);
        if (result.NotFound) return NotFound(new ProblemDetails { Title = result.Error });
        if (result.Conflict) return Conflict(new ProblemDetails { Title = result.Error });
        if (result.Forbidden) return Forbid();
        if (result.Value is null)
            return BadRequest(new ProblemDetails { Title = result.Error ?? "The bill could not be generated." });

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }
}
