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
            // The student is waiting on the page; fail fast instead of the 100-second default.
            Timeout = smtp.TimeoutSeconds * 1000,
        };
        using var mail = new MailMessage(new MailAddress(smtp.From, smtp.FromName), new MailAddress(message.To))
        {
            Subject = message.Subject,
            Body = message.Body,
        };

        try
        {
            await client.SendMailAsync(mail, cancellationToken);
        }
        catch (Exception ex) when (ex is SmtpException or IOException or InvalidOperationException)
        {
            logger.LogError("Account email to {To} could not be sent: {Error}", EmailAddresses.Mask(message.To), ex.Message);
            throw new EmailDeliveryException("The email could not be sent.", ex);
        }
        logger.LogInformation("Account email sent to {To}.", EmailAddresses.Mask(message.To));
    }
}
