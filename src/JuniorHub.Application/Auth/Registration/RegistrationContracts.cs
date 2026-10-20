using FluentValidation;
using JuniorHub.Application.Common;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Auth.Registration;

public sealed record RegisterRequest(string? FullName, string? Phone, string? Email, string? Password, Gender? Gender);

public sealed record ConfirmEmailRequest(string? Email, string? Code);

/// <summary>Which code to send again: after sign-up or after "Forgot password".</summary>
public sealed record ResendCodeRequest(string? Email, CodeFlow Flow);

public enum CodeFlow
{
    Signup,
    PasswordReset,
}

/// <summary>Where the code was sent, for the "Verify your email" page.</summary>
public sealed record CodeSentResponse(string Email);

public static class RegistrationErrors
{
    public static readonly Error EmailTaken = new("EMAIL_TAKEN",
        "An account with this email already exists. Please sign in.", ErrorType.Conflict);
}

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.FullName).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Full name is required.")
            .Must(n => n!.Trim().Length >= 2).WithMessage("Full name is required.")
            .MaximumLength(150).WithMessage("Full name is too long.");

        // Same rule as the Register page.
        RuleFor(x => x.Phone).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Phone number is required.")
            .Matches(@"^\+?[0-9\s-]{8,15}$").WithMessage("Enter a valid phone number.");

        RuleFor(x => x.Email).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Email is required.")
            .MaximumLength(256).WithMessage("Email is too long.")
            .EmailAddress().WithMessage("Enter a valid email address.");

        RuleFor(x => x.Password).StrongPassword();
        RuleFor(x => x.Gender).ChooseGender();
    }
}

public sealed class ConfirmEmailRequestValidator : AbstractValidator<ConfirmEmailRequest>
{
    public ConfirmEmailRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Email is required.").EmailAddress().WithMessage("Enter a valid email address.");
        RuleFor(x => x.Code).NotEmpty().WithMessage("Enter the 6-digit code.").Matches(@"^\d{6}$").WithMessage("Enter the 6-digit code.");
    }
}

public sealed class ResendCodeRequestValidator : AbstractValidator<ResendCodeRequest>
{
    public ResendCodeRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Email is required.").EmailAddress().WithMessage("Enter a valid email address.");
        RuleFor(x => x.Flow).IsInEnum();
    }
}
