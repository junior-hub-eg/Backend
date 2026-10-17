using System.Net;
using System.Net.Mail;
using JuniorHub.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JuniorHub.Infrastructure.Email;

/// <summary>Sends account verification messages through the configured SMTP relay.</summary>
internal sealed class SmtpEmailSender(IOptions<SmtpOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var smtp = options.Value;
        using var client = new SmtpClient(smtp.Host, smtp.Port)
        {
            EnableSsl = smtp.EnableSsl,
            Credentials = string.IsNullOrEmpty(smtp.UserName) ? CredentialCache.DefaultNetworkCredentials : new NetworkCredential(smtp.UserName, smtp.Password),
        };
        using var mail = new MailMessage(smtp.From, message.To, message.Subject, message.Body);
        await client.SendMailAsync(mail, cancellationToken);
        logger.LogInformation("Account email sent to {To}.", message.To);
    }
}
