using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Students;

namespace JuniorHub.Application.Auth;

/// <summary>FR-AUTH-02: a new access token from the refresh cookie. The refresh token is replaced on every use.</summary>
public sealed class RefreshHandler(
    IUserRepository users,
    IStudentRepository students,
    Mentorship.IMentorshipRepository mentors,
    IAdminOwner adminOwner,
    Teachers.ITeacherRepository teachers,
    ITokenService tokens,
    IRefreshTokenStore refreshTokens,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<AuthSession>> HandleAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(refreshToken)) return AuthErrors.SessionExpired;

        var now = clock.GetUtcNow().UtcDateTime;
        var userId = await refreshTokens.UseAsync(refreshToken, now, cancellationToken);
        if (userId is null) return AuthErrors.SessionExpired;

        var user = await users.FindByIdAsync(userId.Value, cancellationToken);
        var response = user is { IsActive: true } && !user.IsLockedOut(now)
            ? await AuthResponses.ForAsync(user, students, mentors, adminOwner, teachers, tokens.CreateAccessToken(user, now), cancellationToken)
            : null;
        if (user is null || response is null)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return AuthErrors.SessionExpired;
        }

        var replacement = refreshTokens.Issue(user.Id, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new AuthSession(response, replacement);
    }
}
