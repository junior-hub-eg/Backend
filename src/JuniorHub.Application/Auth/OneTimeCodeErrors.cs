using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;

namespace JuniorHub.Application.Auth;

public static class OneTimeCodeErrors
{
    public static readonly Error ResendTooSoon =
        new("CODE_RESEND_TOO_SOON", "Please wait a little before asking for a new code.", ErrorType.TooManyRequests);

    public static Error From(OneTimeCodeCheck check) => check switch
    {
        OneTimeCodeCheck.Expired => new("CODE_EXPIRED", "This code has expired. Ask for a new one.", ErrorType.Validation),
        OneTimeCodeCheck.TooManyAttempts => new("CODE_TOO_MANY_ATTEMPTS", "Too many wrong tries. Ask for a new code.", ErrorType.Validation),
        _ => new("CODE_INVALID", "The code is not correct. Check your email and try again.", ErrorType.Validation),
    };
}

internal static class OneTimeCodeEmails
{
    public static EmailMessage For(string email, OneTimeCodePurpose purpose, string code) => purpose switch
    {
        OneTimeCodePurpose.EmailConfirmation => new(email, "Your Junior Hub verification code",
            $"Welcome to Junior Hub! Your verification code is {code}. It expires in a few minutes."),
        _ => new(email, "Reset your Junior Hub password",
            $"Your code to reset your Junior Hub password is {code}. It expires in a few minutes. If you did not ask for it, you can ignore this email."),
    };
}
