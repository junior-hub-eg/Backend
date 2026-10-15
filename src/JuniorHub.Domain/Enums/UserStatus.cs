namespace JuniorHub.Domain.Enums;

/// <summary>Where an account is in its life. Only Active accounts can log in.</summary>
public enum UserStatus
{
    /// <summary>Created by the school; the student activates it with a code or link and chooses a password.</summary>
    PendingActivation,

    /// <summary>Self-registered; waiting for the email code.</summary>
    PendingEmailConfirmation,

    Active,
}
