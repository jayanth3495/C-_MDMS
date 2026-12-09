using MDMS.Application;
using MDMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/bills/{billId:int}/payments")]
[Authorize(Roles = MdmsRoles.EndUser)]
public sealed class PaymentsController(IReadService readService, IPhase3Service phase3Service) : ApiControllerBase(readService)
{
    [HttpPost("mock")]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> MakeMockPayment(int billId, [FromBody] MockPaymentRequest request, CancellationToken cancellationToken)
    {
        if (CustomerScopeId is not int customerId) return Forbid();
        var result = await phase3Service.MockCustomerPaymentAsync(customerId, billId, request, cancellationToken);
        if (result.NotFound) return NotFound(new ProblemDetails { Title = result.Error });
        if (result.Forbidden) return Forbid();
        if (result.Conflict) return Conflict(new ProblemDetails { Title = result.Error });
        return result.Value is not null
            ? Ok(result.Value)
            : BadRequest(new ProblemDetails { Title = result.Error ?? "Unable to process the payment." });
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<PaymentResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<PaymentResponse>>> GetPaymentHistory(int billId, CancellationToken cancellationToken)
    {
        if (CustomerScopeId is not int customerId) return Forbid();
        var result = await phase3Service.GetCustomerPaymentHistoryAsync(customerId, billId, cancellationToken);
        if (result.NotFound) return NotFound(new ProblemDetails { Title = result.Error });
        if (result.Forbidden) return Forbid();
        return result.Value is null
            ? BadRequest(new ProblemDetails { Title = result.Error ?? "Unable to retrieve payment history." })
            : Ok(result.Value);
    }
}
