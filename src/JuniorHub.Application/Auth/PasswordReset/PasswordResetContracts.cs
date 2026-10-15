using FluentValidation;
using JuniorHub.Application.Common;

namespace JuniorHub.Application.Auth.PasswordReset;

public sealed record ForgotPasswordRequest(string? Email);

public sealed record VerifyResetCodeRequest(string? Email, string? Code);

/// <summary>Allows one password reset for a few minutes; pass it to <see cref="ResetPasswordRequest"/>.</summary>
public sealed record ResetTicketResponse(string ResetToken);

public sealed record ResetPasswordRequest(string? ResetToken, string? Password, string? ConfirmPassword);

public static class PasswordResetErrors
{
    public static readonly Error TicketInvalid = new("RESET_EXPIRED",
        "This reset has expired. Please ask for a new code.", ErrorType.Validation);
}

public sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator() =>
        RuleFor(x => x.Email).NotEmpty().WithMessage("Email is required.").EmailAddress().WithMessage("Enter a valid email address.");
}

public sealed class VerifyResetCodeRequestValidator : AbstractValidator<VerifyResetCodeRequest>
{
    public VerifyResetCodeRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Email is required.").EmailAddress().WithMessage("Enter a valid email address.");
        RuleFor(x => x.Code).NotEmpty().WithMessage("Enter the 6-digit code.").Matches(@"^\d{6}$").WithMessage("Enter the 6-digit code.");
    }
}

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.ResetToken).NotEmpty().WithMessage("This reset has expired. Please ask for a new code.");
        RuleFor(x => x.Password).StrongPassword();
        RuleFor(x => x.ConfirmPassword).Equal(x => x.Password).WithMessage("Passwords don't match.");
    }
}
