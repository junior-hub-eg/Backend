using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;

namespace JuniorHub.Application.Auth.Registration;

/// <summary>
/// Self sign-up: an independent student account (no school, grade or class) that becomes active once the email code is
/// confirmed; or, since 23 Oct 2026, a mentor (monitor) or a school teacher, who then waits for the admin's approval.
/// </summary>
public sealed class RegisterHandler(
    IValidator<RegisterRequest> validator,
    IUserRepository users,
    IStudentRepository students,
    ISignupRepository signup,
    Platform.IPlatformSettings settings,
    IPasswordHasher passwordHasher,
    IOneTimeCodeStore codes,
    IEmailSender email,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<CodeSentResponse>> HandleAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;

        var now = clock.GetUtcNow().UtcDateTime;
        var user = await users.FindByEmailAsync(request.Email!, cancellationToken);

        // Signing up again before confirming just sends a new code to the same unconfirmed account.
        if (user is not null && user.Status != UserStatus.PendingEmailConfirmation) return RegistrationErrors.EmailTaken;

        if (user is null)
        {
            var role = request.Role ?? UserRole.Student;
            // System Settings: closing registration stops student sign-up; monitors and teachers wait for approval anyway.
            if (role == UserRole.Student && !(await settings.GetAsync(cancellationToken)).AllowStudentRegistration)
                return Platform.PlatformErrors.RegistrationClosed;
            Guid? trackId = null;
            if (role == UserRole.Mentor && (trackId = await signup.GetTrackIdAsync(request.TrackCode!.Trim().ToUpperInvariant(), cancellationToken)) is null)
                return RegistrationErrors.TrackNotFound;
            if (role == UserRole.Teacher && !await signup.SchoolExistsAsync(request.SchoolId!.Value, cancellationToken))
                return RegistrationErrors.SchoolNotFound;

            user = User.Register(Guid.NewGuid(), request.Email!, passwordHasher.Hash(request.Password!), request.FullName!, request.Phone!, now, role);
            users.Add(user);
            switch (role)
            {
                case UserRole.Mentor:
                    signup.Add(SignupProfiles.Mentor(user, request, trackId!.Value));
                    break;
                case UserRole.Teacher:
                    signup.Add(new Teacher(user.Id, request.SchoolId!.Value, request.Subjects!, request.Grades!));
                    break;
                default:
                    var student = Student.CreateIndependent(user.Id, Guid.NewGuid());
                    StudentGender.Apply(student, request.Gender!.Value);
                    students.Add(student);
                    break;
            }
        }

        var code = await codes.IssueCodeAsync(user.Id, OneTimeCodePurpose.EmailConfirmation, now, cancellationToken);
        if (code is null) return OneTimeCodeErrors.ResendTooSoon;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await email.SendAsync(OneTimeCodeEmails.For(user.Email, OneTimeCodePurpose.EmailConfirmation, code), cancellationToken);
        return new CodeSentResponse(user.Email);
    }
}

/// <summary>"Verify your email" after sign-up: the right code activates the account.</summary>
public sealed class ConfirmEmailHandler(
    IValidator<ConfirmEmailRequest> validator,
    IUserRepository users,
    IOneTimeCodeStore codes,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<CodeSentResponse>> HandleAsync(ConfirmEmailRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;

        var now = clock.GetUtcNow().UtcDateTime;
        var user = await users.FindByEmailAsync(request.Email!, cancellationToken);
        if (user is null || user.Status != UserStatus.PendingEmailConfirmation) return OneTimeCodeErrors.From(OneTimeCodeCheck.Invalid);

        var check = await codes.CheckCodeAsync(user.Id, OneTimeCodePurpose.EmailConfirmation, request.Code!, now, cancellationToken);
        if (check == OneTimeCodeCheck.Valid) user.ConfirmEmail();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return check == OneTimeCodeCheck.Valid ? new CodeSentResponse(user.Email) : OneTimeCodeErrors.From(check);
    }
}

/// <summary>
/// "Resend" on the Verify page. Always answers the same way for unknown emails, so nobody can
/// find out which emails have accounts.
/// </summary>
public sealed class ResendCodeHandler(
    IValidator<ResendCodeRequest> validator,
    IUserRepository users,
    IOneTimeCodeStore codes,
    IEmailSender email,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<CodeSentResponse>> HandleAsync(ResendCodeRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;

        var user = await users.FindByEmailAsync(request.Email!, cancellationToken);
        var (purpose, expectedStatus) = request.Flow == CodeFlow.Signup
            ? (OneTimeCodePurpose.EmailConfirmation, UserStatus.PendingEmailConfirmation)
            : (OneTimeCodePurpose.PasswordReset, UserStatus.Active);

        if (user is null || user.Status != expectedStatus) return new CodeSentResponse(User.NormalizeEmail(request.Email!));

        var code = await codes.IssueCodeAsync(user.Id, purpose, clock.GetUtcNow().UtcDateTime, cancellationToken);
        if (code is null) return OneTimeCodeErrors.ResendTooSoon;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await email.SendAsync(OneTimeCodeEmails.For(user.Email, purpose, code), cancellationToken);
        return new CodeSentResponse(user.Email);
    }
}

/// <summary>GET auth/signup-options: what the sign-up page offers, without signing in.</summary>
public sealed class GetSignupOptionsHandler(ISignupRepository signup)
{
    public async Task<Result<SignupOptionsDto>> HandleAsync(CancellationToken cancellationToken) => await signup.GetOptionsAsync(cancellationToken);
}

internal static class SignupProfiles
{
    /// <summary>
    /// A mentor who signed up. Hidden from students (inactive) until the admin approves the account; the rest of the
    /// profile (bio, skills, times) is filled in from the mentor's dashboard.
    /// </summary>
    public static Domain.Mentorship.Mentor Mentor(User user, RegisterRequest request, Guid trackId) => new()
    {
        Id = user.Id,
        FullName = user.FullName,
        Title = request.Title!.Trim(),
        TrackId = trackId,
        PhotoUrl = request.Gender == Gender.Female ? "/images/avatars/mentors/woman-1.webp" : "/images/avatars/mentors/man-1.webp",
        YearsOfExperience = request.YearsOfExperience!.Value,
        Rating = 5.0m,
        Languages = "Arabic, English",
        Availability = "",
        Bio = "",
        Skills = "",
        IsActive = false,
    };
}
