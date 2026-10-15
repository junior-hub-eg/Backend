using JuniorHub.Application.Abstractions;

namespace JuniorHub.Application.Auth;

/// <summary>FR-AUTH-05: revoke the refresh token. Works even when the access token has already expired.</summary>
public sealed class LogoutHandler(IRefreshTokenStore refreshTokens, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task HandleAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(refreshToken)) return;
        await refreshTokens.RevokeAsync(refreshToken, clock.GetUtcNow().UtcDateTime, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
