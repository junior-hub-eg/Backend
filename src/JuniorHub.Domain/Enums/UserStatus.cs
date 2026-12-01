namespace JuniorHub.Domain.Enums;

/// <summary>Where an account is in its life. Only Active accounts can log in.</summary>
public enum UserStatus
{
    /// <summary>Created by the school; the student activates it with a code or link and chooses a password.</summary>
    PendingActivation,

    /// <summary>Self-registered; waiting for the email code.</summary>
    PendingEmailConfirmation,

    Active,

    /// <summary>A mentor or teacher who signed up and confirmed the email; waits for the admin (23 Oct 2026).</summary>
    PendingApproval,

    /// <summary>A sign-up the admin turned down. It cannot sign in.</summary>
    Rejected,

    /// <summary>An account the admin turned off (27 Oct 2026). It cannot sign in until the admin turns it on again.</summary>
    Suspended,
}
