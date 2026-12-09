namespace MDMS.Application;

public sealed record LoginRequest(string Email, string Password);
public sealed record AuthenticatedUser(
    int Id,
    string FullName,
    string Email,
    string Role,
    int? ZoneId,
    int? CustomerId,
    bool MustChangePassword = false);

public interface IAuthenticationService
{
    Task<AuthenticatedUser?> ValidateCredentialsAsync(LoginRequest request, CancellationToken cancellationToken);
}
