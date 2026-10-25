using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Auth.Registration;
using JuniorHub.Application.Common;
using JuniorHub.Domain.People;

namespace JuniorHub.Application.Auth.PasswordReset;

/// <summary>
/// "Forgot password": sends a code to an active account. Answers the same way for unknown emails,
/// so nobody can find out which emails have accounts.
/// </summary>
public sealed class ForgotPasswordHandler(
    IValidator<ForgotPasswordRequest> validator,
    IUserRepository users,
    IOneTimeCodeStore codes,
    IEmailSender email,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<CodeSentResponse>> HandleAsync(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;

        var sent = new CodeSentResponse(User.NormalizeEmail(request.Email!));
        var user = await users.FindByEmailAsync(request.Email!, cancellationToken);
        if (user is not { IsActive: true }) return sent;

        var code = await codes.IssueCodeAsync(user.Id, OneTimeCodePurpose.PasswordReset, clock.GetUtcNow().UtcDateTime, cancellationToken);
        if (code is null) return sent; // A code was just sent; do not reveal the account by answering differently.

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await email.SendAsync(OneTimeCodeEmails.For(user.Email, OneTimeCodePurpose.PasswordReset, code), cancellationToken);
        return sent;
    }
}

/// <summary>"Verify your email" after "Forgot password": the right code gives a ticket for the new password.</summary>
public sealed class VerifyResetCodeHandler(
    IValidator<VerifyResetCodeRequest> validator,
    IUserRepository users,
    IOneTimeCodeStore codes,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<ResetTicketResponse>> HandleAsync(VerifyResetCodeRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;

        var now = clock.GetUtcNow().UtcDateTime;
        var user = await users.FindByEmailAsync(request.Email!, cancellationToken);
        if (user is not { IsActive: true }) return OneTimeCodeErrors.From(OneTimeCodeCheck.Invalid);

        var check = await codes.CheckCodeAsync(user.Id, OneTimeCodePurpose.PasswordReset, request.Code!, now, cancellationToken);
        var ticket = check == OneTimeCodeCheck.Valid ? codes.IssueResetTicket(user.Id, now) : null;
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ticket is null ? OneTimeCodeErrors.From(check) : new ResetTicketResponse(ticket);
    }
}

/// <summary>The new password. Every session of the account is signed out.</summary>
public sealed class ResetPasswordHandler(
    IValidator<ResetPasswordRequest> validator,
    IUserRepository users,
    IOneTimeCodeStore codes,
    IRefreshTokenStore refreshTokens,
    IPasswordHasher passwordHasher,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<CodeSentResponse>> HandleAsync(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;

        var now = clock.GetUtcNow().UtcDateTime;
        var userId = await codes.UseResetTicketAsync(request.ResetToken!, now, cancellationToken);
        var user = userId is null ? null : await users.FindByIdAsync(userId.Value, cancellationToken);
        if (user is not { IsActive: true }) return PasswordResetErrors.TicketInvalid;

        user.ChangePassword(passwordHasher.Hash(request.Password!));
        user.MarkPasswordChanged(now);
        await refreshTokens.RevokeAllAsync(user.Id, now, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new CodeSentResponse(user.Email);
    }
}
