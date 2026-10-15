using FluentValidation;

namespace JuniorHub.Application.Auth;

/// <summary>
/// One password rule for every page (decision of 15 Oct 2026), worded like the Create login page:
/// at least 8 characters, letters and numbers, and a special character.
/// </summary>
public static class PasswordRules
{
    public const int MinLength = 8;
    public const int MaxLength = 128;

    public static IRuleBuilderOptions<T, string?> StrongPassword<T>(this IRuleBuilderInitial<T, string?> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Password is required.")
            .MaximumLength(MaxLength).WithMessage("Password is too long.")
            .MinimumLength(MinLength).WithMessage($"Use at least {MinLength} characters.")
            .Must(p => p!.Any(char.IsLetter) && p!.Any(char.IsDigit)).WithMessage("Use letters and numbers.")
            .Must(p => p!.Any(c => !char.IsLetterOrDigit(c))).WithMessage("Include a special character, for example ! @ # $.");
}
