using MDMS.Application;
using MDMS.Domain;
using MDMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/bills/{billId:int}/payments")]
[Authorize(Roles = MdmsRoles.EndUser)]
public sealed class PaymentsController(
    IReadService readService,
    IPaymentService paymentService) : ApiControllerBase(readService)
{
    /// <summary>
    /// Processes a mock payment for the authenticated end user's bill.
    /// </summary>
    [HttpPost("mock")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> MakeMockPayment(
        int billId,
        [FromBody] MockPaymentRequest request,
        CancellationToken cancellationToken)
    {
        // Never accept the customer ID from the client.
        if (CustomerScopeId is not int customerId)
            return Forbid();

        var result = await paymentService.MakePaymentAsync(
            billId,
            customerId,
            request.Method,
            cancellationToken);

        if (result.NotFound)
            return NotFound();

        if (result.Conflict)
        {
            return Conflict(new ProblemDetails
            {
                Title = result.Error ?? "This bill cannot be paid again."
            });
        }

        if (result.Forbidden)
            return Forbid();

        // A failed simulated payment is still a completed transaction.
        // Return its details so the frontend can display the failure status.
        if (result.Value is not null)
        {
            return Ok(new
            {
                payment = result.Value,
                message = result.Error
            });
        }

        return BadRequest(new ProblemDetails
        {
            Title = result.Error ?? "Unable to process the payment."
        });
    }

    /// <summary>
    /// Gets payment history for a bill owned by the authenticated end user.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPaymentHistory(
        int billId,
        CancellationToken cancellationToken)
    {
        if (CustomerScopeId is not int customerId)
            return Forbid();

        var result = await paymentService.GetPaymentHistoryAsync(
            billId,
            customerId,
            cancellationToken);

        if (result.NotFound)
            return NotFound();

        if (result.Forbidden)
            return Forbid();

        if (result.Value is null)
        {
            return BadRequest(new ProblemDetails
            {
                Title = result.Error ?? "Unable to retrieve payment history."
            });
        }

        return Ok(result.Value);
    }
}

/// <summary>
/// Request body for a mock payment.
/// </summary>
public sealed record MockPaymentRequest(PaymentMethod Method);