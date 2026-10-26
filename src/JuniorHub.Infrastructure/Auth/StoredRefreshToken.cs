namespace JuniorHub.Infrastructure.Auth;

/// <summary>
/// A refresh token for "Remember me" (FR-AUTH-02). Only the SHA-256 hash is stored, so a copy of the
/// database cannot be used to sign in. Not in JH-DCS: it is a technical table of the Infrastructure layer.
/// </summary>
internal sealed class StoredRefreshToken
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid UserId { get; init; }
    public required string TokenHash { get; init; }
    public DateTime CreatedUtc { get; init; }
    public DateTime ExpiresUtc { get; init; }
    public DateTime? RevokedUtc { get; set; }

    /// <summary>Where the session was signed in (security log, 26 Oct 2026); empty for older tokens.</summary>
    public string? CreatedByIp { get; init; }
    public string? UserAgent { get; init; }

    public bool IsActive(DateTime nowUtc) => RevokedUtc is null && ExpiresUtc > nowUtc;
}
