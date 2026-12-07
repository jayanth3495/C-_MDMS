using MDMS.Application;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace MDMS.Infrastructure.Identity;

public sealed class SmtpEmailService(IConfiguration configuration, ILogger<SmtpEmailService> logger) : IEmailService
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(configuration["Smtp:Host"]) &&
        !string.IsNullOrWhiteSpace(configuration["Smtp:SenderEmail"]);

    public async Task SendAsync(string recipient, string subject, string plainTextBody, string htmlBody, CancellationToken cancellationToken)
    {
        var settings = configuration.GetSection("Smtp");
        var host = settings["Host"];
        var senderEmail = settings["SenderEmail"];
        var senderName = settings["SenderName"] ?? "MDMS";
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(senderEmail))
            throw new InvalidOperationException("SMTP Host and SenderEmail must be configured to send email.");

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(senderName, senderEmail));
        message.To.Add(MailboxAddress.Parse(recipient));
        message.Subject = subject;
        var body = new BodyBuilder { TextBody = plainTextBody, HtmlBody = htmlBody };
        message.Body = body.ToMessageBody();

        var port = int.TryParse(settings["Port"], out var configuredPort) ? configuredPort : 587;
        var mode = string.Equals(settings["Mode"], "SslOnConnect", StringComparison.OrdinalIgnoreCase)
            ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTls;

        using var client = new SmtpClient();
        await client.ConnectAsync(host, port, mode, cancellationToken);
        var username = settings["Username"];
        var password = settings["Password"];
        if (!string.IsNullOrWhiteSpace(username))
            await client.AuthenticateAsync(username, password ?? string.Empty, cancellationToken);
        await MailKit.IMailTransportExtensions.SendAsync(client, message, cancellationToken, null);
        await client.DisconnectAsync(true, cancellationToken);
        logger.LogInformation("Sent configured MDMS email.");
    }
}
