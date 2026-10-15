namespace JuniorHub.Application.Abstractions;

/// <summary>Why a one-time code was sent.</summary>
public enum OneTimeCodePurpose
{
    EmailConfirmation,
    PasswordReset,
}

public enum OneTimeCodeCheck
{
    Valid,
    Invalid,
    Expired,
    TooManyAttempts,
}

/// <summary>
/// Six-digit email codes and the short-lived ticket that follows a verified reset code. Only hashes
/// are stored. Changes are saved with <see cref="IUnitOfWork.SaveChangesAsync"/>.
/// </summary>
public interface IOneTimeCodeStore
{
    /// <summary>
    /// A new code for the user and purpose; earlier unused ones stop working. Null when the last code was
    /// sent too recently to send another (resend cooldown).
    /// </summary>
    Task<string?> IssueCodeAsync(Guid userId, OneTimeCodePurpose purpose, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Checks a code; a valid code is used up, a wrong one counts as a failed attempt.</summary>
    Task<OneTimeCodeCheck> CheckCodeAsync(Guid userId, OneTimeCodePurpose purpose, string code, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>A ticket that allows one password reset for a few minutes after the reset code was verified.</summary>
    string IssueResetTicket(Guid userId, DateTime nowUtc);

    /// <summary>Uses a reset ticket once: its user, or null when it is unknown, expired or used.</summary>
    Task<Guid?> UseResetTicketAsync(string ticket, DateTime nowUtc, CancellationToken cancellationToken);
}
