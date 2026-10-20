using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;

namespace JuniorHub.Application.Auth.Registration;

/// <summary>
/// Self sign-up: an independent student account (no school, grade or class) that becomes active
/// once the email code is confirmed.
/// </summary>
public sealed class RegisterHandler(
    IValidator<RegisterRequest> validator,
    IUserRepository users,
    IStudentRepository students,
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
            user = User.Register(Guid.NewGuid(), request.Email!, passwordHasher.Hash(request.Password!), request.FullName!, request.Phone!, now);
            users.Add(user);
            var student = Student.CreateIndependent(user.Id, Guid.NewGuid());
            StudentGender.Apply(student, request.Gender!.Value);
            students.Add(student);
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
