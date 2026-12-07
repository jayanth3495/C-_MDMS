namespace MDMS.Application;

public interface IEmailService
{
    bool IsConfigured { get; }
    Task SendAsync(string recipient, string subject, string plainTextBody, string htmlBody, CancellationToken cancellationToken);
}

public interface IAccountWorkflowService
{
    Task<bool> SendPasswordResetAsync(string email, string frontendBaseUrl, CancellationToken cancellationToken);
    Task<bool> ResetPasswordAsync(string email, string token, string newPassword);
    Task<bool> SendAccountSetupAsync(int userId, string frontendBaseUrl, CancellationToken cancellationToken);
    Task<bool> CompleteAccountSetupAsync(int userId, string token, string newPassword);
    Task<bool> ChangePasswordAsync(int userId, string currentPassword, string newPassword);
}
