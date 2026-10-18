using JuniorHub.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SendGrid;
using SendGrid.Helpers.Mail;

namespace JuniorHub.Infrastructure.Email;

/// <summary>Sends emails using the SendGrid HTTP Web API.</summary>
internal sealed class SendGridEmailSender(IOptions<SendGridOptions> options, ILogger<SendGridEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var client = new SendGridClient(settings.ApiKey);
        var from = new EmailAddress(settings.FromEmail, settings.FromName);
        var to = new EmailAddress(message.To);

        var htmlContent = $"<div style=\"font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Helvetica, Arial, sans-serif; font-size: 16px; line-height: 1.5; color: #333;\"><p>{message.Body.Replace("\n", "<br/>")}</p></div>";
        var msg = MailHelper.CreateSingleEmail(from, to, message.Subject, message.Body, htmlContent);

        var response = await client.SendEmailAsync(msg, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Body.ReadAsStringAsync(cancellationToken);
            logger.LogError("SendGrid API request failed with status {StatusCode}: {ErrorBody}", response.StatusCode, errorBody);
            throw new InvalidOperationException($"SendGrid API failed with status {response.StatusCode}: {errorBody}");
        }

        logger.LogInformation("Account email sent via SendGrid API to {To} (Status: {StatusCode}).", message.To, response.StatusCode);
    }
}
