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
        catch (Exception ex) when (ex is SmtpCommandException or SmtpProtocolException or IOException or OperationCanceledException)
        {
            logger.LogError(ex, "SMTP delivery failed for {To}.", message.To);
            throw;
        }
        logger.LogInformation("Account email sent to {To}.", message.To);
    }
}
