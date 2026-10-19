using JuniorHub.Application.Abstractions;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace JuniorHub.Infrastructure.Email;

/// <summary>Sends account verification messages through the configured SMTP relay.</summary>
internal sealed class SmtpEmailSender(IOptions<SmtpOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var smtp = options.Value;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(smtp.TimeoutSeconds));

        var mail = new MimeMessage();
        mail.From.Add(MailboxAddress.Parse(smtp.From));
        mail.To.Add(MailboxAddress.Parse(message.To));
        mail.Subject = message.Subject;
        mail.Body = new TextPart("plain") { Text = message.Body };

        using var client = new SmtpClient();
        try
        {
            await client.ConnectAsync(smtp.Host, smtp.Port,
                smtp.EnableSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.None, timeout.Token);
            await client.AuthenticateAsync(smtp.UserName!, smtp.Password!, timeout.Token);
            await client.SendAsync(mail, timeout.Token);
            await client.DisconnectAsync(true, timeout.Token);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Any failure (connection, TLS, login, a rejected sender or recipient, a timeout) becomes EMAIL_NOT_SENT (503),
            // so the student is told to try again instead of seeing an unexpected error. The log says why, without secrets.
            logger.LogError(ex, "SMTP delivery to {To} failed via {Host}:{Port} ({Reason}).",
                EmailAddresses.Mask(message.To), smtp.Host, smtp.Port, Describe(ex));
            throw new EmailDeliveryException("The email could not be sent.", ex);
        }
        logger.LogInformation("Account email sent to {To}.", EmailAddresses.Mask(message.To));
    }

    /// <summary>What went wrong, in the SMTP server's own words where there are some.</summary>
    internal static string Describe(Exception ex) => ex switch
    {
        AuthenticationException => $"login rejected: {ex.Message}",
        SmtpCommandException c => $"{c.ErrorCode} {(int)c.StatusCode}: {c.Message}",
        SmtpProtocolException => $"protocol error: {ex.Message}",
        OperationCanceledException => "timed out",
        _ => $"{ex.GetType().Name}: {ex.Message}",
    };
}
