namespace JuniorHub.Infrastructure.Auth;

internal enum OneTimeCodeKind
{
    EmailConfirmation,
    PasswordReset,
    ResetTicket,
}

/// <summary>
/// An email code or a reset ticket. Only a SHA-256 hash is stored. Not in JH-DCS: a technical table of the
/// Infrastructure layer, like the refresh tokens.
/// </summary>
internal sealed class StoredOneTimeCode
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid UserId { get; init; }
    public OneTimeCodeKind Kind { get; init; }
    public required string SecretHash { get; init; }
    public DateTime CreatedUtc { get; init; }
    public DateTime ExpiresUtc { get; init; }
    public DateTime? ConsumedUtc { get; set; }
    public int FailedAttempts { get; set; }
}
