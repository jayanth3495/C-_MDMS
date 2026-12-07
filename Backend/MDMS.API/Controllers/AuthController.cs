using System.ComponentModel.DataAnnotations;
using MDMS.API.Authentication;
using MDMS.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

public sealed record SignInRequest([Required, EmailAddress] string Email, [Required] string Password);
public sealed record SignInResponse(string AccessToken, DateTimeOffset ExpiresAt, AuthenticatedUser User);

[ApiController]
[Route("api/auth")]
[Authorize]
public sealed class AuthController(IAuthenticationService authentication, AccessTokenIssuer tokenIssuer) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(SignInResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<SignInResponse>> Login(SignInRequest request, CancellationToken cancellationToken)
    {
        var user = await authentication.ValidateCredentialsAsync(
            new LoginRequest(request.Email, request.Password), cancellationToken);
        if (user is null)
            return Unauthorized(new ProblemDetails { Title = "Invalid email or password.", Status = StatusCodes.Status401Unauthorized });

        var (token, expiresAt) = tokenIssuer.Issue(user);
        return Ok(new SignInResponse(token, expiresAt, user));
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword([FromBody] EmailRequest request, IAccountWorkflowService workflows,
        IConfiguration configuration, CancellationToken cancellationToken)
    {
        var baseUrl = configuration["Frontend:BaseUrl"];
        try
        {
            if (!string.IsNullOrWhiteSpace(baseUrl) && Uri.TryCreate(baseUrl, UriKind.Absolute, out _))
                await workflows.SendPasswordResetAsync(request.Email, baseUrl, cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            HttpContext.RequestServices.GetRequiredService<ILogger<AuthController>>()
                .LogError(exception, "Password-reset email service is not configured.");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            HttpContext.RequestServices.GetRequiredService<ILogger<AuthController>>()
                .LogError(exception, "Password-reset email could not be delivered.");
        }
        return Ok(new { message = "If the account exists, reset instructions will be sent when email delivery is available." });
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, IAccountWorkflowService workflows)
    {
        var completed = await workflows.ResetPasswordAsync(request.Email, request.Token, request.NewPassword);
        return completed ? NoContent() : BadRequest(new ProblemDetails { Title = "The password reset link is invalid or expired." });
    }

    [HttpPost("setup-account")]
    [AllowAnonymous]
    public async Task<IActionResult> SetupAccount([FromBody] AccountSetupRequest request, IAccountWorkflowService workflows)
    {
        var completed = await workflows.CompleteAccountSetupAsync(request.UserId, request.Token, request.NewPassword);
        return completed ? NoContent() : BadRequest(new ProblemDetails { Title = "The account setup link is invalid or expired." });
    }

    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, IAccountWorkflowService workflows)
    {
        var userId = User.FindFirst("sub")?.Value;
        if (!int.TryParse(userId, out var id)) return Unauthorized();
        var completed = await workflows.ChangePasswordAsync(id, request.CurrentPassword, request.NewPassword);
        return completed ? NoContent() : BadRequest(new ProblemDetails { Title = "The current password is incorrect or the new password does not meet policy." });
    }
}

public sealed record EmailRequest([Required, EmailAddress] string Email);
public sealed record ResetPasswordRequest([Required, EmailAddress] string Email, [Required] string Token, [Required, MinLength(12)] string NewPassword);
public sealed record AccountSetupRequest([Range(1, int.MaxValue)] int UserId, [Required] string Token, [Required, MinLength(12)] string NewPassword);
public sealed record ChangePasswordRequest([Required] string CurrentPassword, [Required, MinLength(12)] string NewPassword);
