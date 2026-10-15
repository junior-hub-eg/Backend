namespace JuniorHub.Application.Abstractions;

/// <summary>Sends emails to students. In demo mode nothing is sent (decision of 15 Oct 2026).</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

public sealed record EmailMessage(string To, string Subject, string Body);
