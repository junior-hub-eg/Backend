using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Auth.Activation;

/// <summary>The code typed by the student, or the link from the school. One of the two.</summary>
public record ActivationKey(string? Code, string? Link);

public sealed record CheckActivationRequest(string? Code, string? Link) : ActivationKey(Code, Link);

public sealed record CompleteActivationRequest(string? Code, string? Link, string? Password, string? ConfirmPassword, Gender? Gender)
    : ActivationKey(Code, Link);

/// <summary>"Confirm your details" (step 2) and the email shown read-only on "Create your login" (step 3).</summary>
public sealed record ActivationDetailsResponse(string FullName, string Email, string School, int Grade, string ClassName);

public sealed record ActivationCompletedResponse(string Email);

public static class ActivationErrors
{
    // The "This code is not valid" page: wording from the frontend.
    public static readonly Error Invalid = new("ACTIVATION_INVALID",
        "The activation code you entered is incorrect or has expired.", ErrorType.NotFound);

    public static readonly Error AlreadyUsed = new("ACTIVATION_USED",
        "This account is already active. Please sign in.", ErrorType.Conflict);
}
