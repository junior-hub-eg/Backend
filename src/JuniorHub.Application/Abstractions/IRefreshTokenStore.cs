namespace JuniorHub.Application.Abstractions;

/// <summary>
/// Refresh tokens for "Remember me" (FR-AUTH-02). Only a hash of each token is stored. Changes are
/// saved with <see cref="IUnitOfWork.SaveChangesAsync"/>.
/// </summary>
public interface IRefreshTokenStore
{
    RefreshToken Issue(Guid userId, DateTime nowUtc);

    /// <summary>
    /// Uses a refresh token once: returns its user and revokes it, or null when it is unknown,
    /// expired or already used. The caller issues the replacement (rotation).
    /// </summary>
    Task<Guid?> UseAsync(string token, DateTime nowUtc, CancellationToken cancellationToken);

    Task RevokeAsync(string token, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Signs the user out everywhere, for example after a password reset.</summary>
    Task RevokeAllAsync(Guid userId, DateTime nowUtc, CancellationToken cancellationToken);
}

public sealed record RefreshToken(string Token, DateTime ExpiresUtc);
