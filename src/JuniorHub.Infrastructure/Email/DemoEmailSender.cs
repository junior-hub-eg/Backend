using JuniorHub.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace JuniorHub.Infrastructure.Email;

/// <summary>
/// Demo mode (decision of 15 Oct 2026): no email leaves the server. The message, including the code, is written
/// to the log so the team can read it. Replace with a real sender before real students use the platform.
/// </summary>
internal sealed class DemoEmailSender(ILogger<DemoEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        logger.LogInformation("Demo email (not sent) to {To}: {Subject}. {Body}", EmailAddresses.Mask(message.To), message.Subject, message.Body);
        return Task.CompletedTask;
    }
}
