using FluentValidation;
using JuniorHub.Application.Students;
using JuniorHub.Domain.People;

namespace JuniorHub.Application.Auth.Activation;

internal static class ActivationKeyRules
{
    public static void AddKeyRules<T>(this AbstractValidator<T> validator) where T : ActivationKey
    {
        validator.RuleFor(x => x).Must(x => !string.IsNullOrWhiteSpace(x.Code) || !string.IsNullOrWhiteSpace(x.Link))
            .WithName("code").WithMessage("Enter the activation code or paste the link from your school.");

        validator.When(x => !string.IsNullOrWhiteSpace(x.Code), () =>
            validator.RuleFor(x => x.Code)
                .Must(c => ActivationInvite.NormalizeCode(c!).Length == ActivationInvite.CodeLength)
                .WithMessage($"Enter the full {ActivationInvite.CodeLength}-character code."));

        validator.When(x => string.IsNullOrWhiteSpace(x.Code) && !string.IsNullOrWhiteSpace(x.Link), () =>
            validator.RuleFor(x => x.Link).MaximumLength(500).Must(l => ActivationLinks.TokenFrom(l!) is not null)
                .WithMessage("Enter a valid activation link."));
    }
}

public sealed class CheckActivationRequestValidator : AbstractValidator<CheckActivationRequest>
{
    public CheckActivationRequestValidator() => this.AddKeyRules();
}

public sealed class CompleteActivationRequestValidator : AbstractValidator<CompleteActivationRequest>
{
    public CompleteActivationRequestValidator()
    {
        this.AddKeyRules();
        RuleFor(x => x.Password).StrongPassword();
        RuleFor(x => x.ConfirmPassword).Equal(x => x.Password).WithMessage("Passwords don't match.");
        RuleFor(x => x.Gender).ChooseGender();
    }
}

public static class ActivationLinks
{
    /// <summary>
    /// The token at the end of an activation link such as https://juniorhub.com/activate/xxxxxxxx.
    /// A pasted bare token is accepted too.
    /// </summary>
    public static string? TokenFrom(string link)
    {
        var text = link.Trim();
        if (Uri.TryCreate(text, UriKind.Absolute, out var uri))
        {
            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            return segments is [.., "activate", var token] && IsToken(token) ? token : null;
        }
        return IsToken(text) ? text : null;
    }

    private static bool IsToken(string value) =>
        value.Length is >= 16 and <= 100 && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
