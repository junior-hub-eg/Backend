using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;

namespace JuniorHub.Application.Auth;

/// <summary>FR-AUTH-01 to FR-AUTH-04: log a student in with email and password.</summary>
public sealed class LoginHandler(
    IValidator<LoginRequest> validator,
    IUserRepository users,
    IStudentRepository students,
    IPasswordHasher passwordHasher,
    ITokenService tokens,
    IRefreshTokenStore refreshTokens,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<AuthSession>> HandleAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;

        var now = clock.GetUtcNow().UtcDateTime;
        var user = await users.FindByEmailAsync(request.Email!, cancellationToken);
        if (user?.PasswordHash is null) return AuthErrors.InvalidCredentials; // unknown, or school account not activated yet
        if (user.IsLockedOut(now)) return Locked(user, now);

        if (!passwordHasher.Verify(user.PasswordHash, request.Password!))
        {
            user.RecordFailedLogin(now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return user.IsLockedOut(now) ? Locked(user, now) : AuthErrors.InvalidCredentials;
        }

        // Only after the right password, so the answer does not reveal unconfirmed accounts.
        if (user.Status == UserStatus.PendingEmailConfirmation) return AuthErrors.EmailNotConfirmed;

        var student = await students.GetWithUserAndSchoolAsync(user.Id, cancellationToken);
        if (student is null) return AuthErrors.NotAStudent;

        user.RecordSuccessfulLogin(now);
        var refreshToken = request.RememberMe ? refreshTokens.Issue(user.Id, now) : null;
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new AuthSession(AuthResponses.For(user, student, tokens.CreateAccessToken(user, now)), refreshToken);
    }

    private static Error Locked(User user, DateTime now) =>
        AuthErrors.AccountLocked((int)Math.Ceiling((user.LockoutEndUtc!.Value - now).TotalMinutes));
}

internal static class AuthResponses
{
    public static AuthResponse For(User user, Student student, AccessToken token) =>
        new(token.Token, token.ExpiresInSeconds,
            new StudentSummary(student.Id, Names.FirstName(user.FullName), student.Grade, student.ClassName));
}
