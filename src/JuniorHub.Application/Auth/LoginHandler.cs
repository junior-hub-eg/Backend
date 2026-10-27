using JuniorHub.Application.Mentorship;
using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;

namespace JuniorHub.Application.Auth;

/// <summary>
/// FR-AUTH-01 to FR-AUTH-04: log a student, mentor, teacher or the admin in with email and password. The admin login page
/// passes adminOnly, so a student or mentor cannot sign in there; the main login does not sign the admin in (separate
/// systems, 26 Oct 2026).
/// </summary>
public sealed class LoginHandler(
    IValidator<LoginRequest> validator,
    IUserRepository users,
    IStudentRepository students,
    IMentorshipRepository mentors,
    IAdminOwner adminOwner,
    Teachers.ITeacherRepository teachers,
    IPasswordHasher passwordHasher,
    ITokenService tokens,
    IRefreshTokenStore refreshTokens,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    Admin.Security.ILoginAttemptLog loginAttempts)
{
    /// <summary>Signs in and records the attempt, successful or not, in the security log (26 Oct 2026).</summary>
    public async Task<Result<AuthSession>> HandleAsync(LoginRequest request, CancellationToken cancellationToken, bool adminOnly = false)
    {
        var attempt = new Attempt();
        var result = await SignInAsync(request, attempt, adminOnly, cancellationToken);
        await loginAttempts.RecordAsync(
            request.Email?.Trim() ?? "", attempt.User, result.IsSuccess, result.Error?.Code, adminOnly, cancellationToken);
        return result;
    }

    private sealed class Attempt
    {
        public User? User { get; set; }
    }

    private async Task<Result<AuthSession>> SignInAsync(LoginRequest request, Attempt attempt, bool adminOnly, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;

        var now = clock.GetUtcNow().UtcDateTime;
        var user = await users.FindByEmailAsync(request.Email!, cancellationToken);
        attempt.User = user;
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
        if (user.Status == UserStatus.PendingApproval) return AuthErrors.AccountPendingApproval;
        if (user.Status == UserStatus.Rejected) return AuthErrors.AccountRejected;
        if (user.Status == UserStatus.Suspended) return AuthErrors.AccountSuspended;
        if (adminOnly && user.Role != UserRole.Admin) return AuthErrors.NotAnAdmin;
        if (!adminOnly && user.Role == UserRole.Admin) return AuthErrors.InvalidCredentials;

        var response = await AuthResponses.ForAsync(user, students, mentors, adminOwner, teachers, tokens.CreateAccessToken(user, now), cancellationToken);
        if (response is null) return AuthErrors.NotAStudent;

        user.RecordSuccessfulLogin(now);
        var refreshToken = request.RememberMe ? refreshTokens.Issue(user.Id, now) : null;
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new AuthSession(response, refreshToken);
    }

    private static Error Locked(User user, DateTime now) =>
        AuthErrors.AccountLocked((int)Math.Ceiling((user.LockoutEndUtc!.Value - now).TotalMinutes));
}

internal static class AuthResponses
{
    public static AuthResponse For(User user, Student student, AccessToken token) =>
        new(token.Token, token.ExpiresInSeconds,
            new StudentSummary(student.Id, Names.FirstName(user.FullName), student.Grade, student.ClassName));

    /// <summary>The response for a student, mentor or admin account; null when a student or mentor account has no profile.</summary>
    public static async Task<AuthResponse?> ForAsync(
        User user, IStudentRepository students, IMentorshipRepository mentors, IAdminOwner adminOwner, Teachers.ITeacherRepository teachers,
        AccessToken token, CancellationToken cancellationToken)
    {
        if (user.Role == UserRole.Teacher)
        {
            var teacher = await teachers.GetProfileAsync(user.Id, cancellationToken);
            return teacher is null ? null : new AuthResponse(token.Token, token.ExpiresInSeconds, null, nameof(UserRole.Teacher),
                Teacher: new TeacherSummary(user.Id, Names.FirstName(user.FullName), user.FullName, teacher.School.Name));
        }
        if (user.Role == UserRole.Admin)
            return new AuthResponse(token.Token, token.ExpiresInSeconds, null, nameof(UserRole.Admin),
                Admin: new AdminSummary(user.Id, Names.FirstName(user.FullName), user.FullName, adminOwner.IsOwner(user.Email)));

        if (user.Role == UserRole.Mentor)
        {
            var mentor = await mentors.GetMentorAsync(user.Id, cancellationToken);
            return mentor is null ? null : new AuthResponse(token.Token, token.ExpiresInSeconds, null, nameof(UserRole.Mentor),
                new MentorSummary(mentor.Id, Names.FirstName(mentor.FullName), mentor.FullName, mentor.Title, mentor.TrackCode));
        }
        var student = await students.GetWithUserAndSchoolAsync(user.Id, cancellationToken);
        return student is null ? null : For(user, student, token);
    }
}
