using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Platform;

/// <summary>A sign-in on the main or the admin login page, successful or not (security log, 26 Oct 2026).</summary>
public sealed class LoginAttempt : Entity
{
    public string Email { get; set; } = "";

    /// <summary>The account, when the email belongs to one.</summary>
    public Guid? UserId { get; set; }
    public string? Role { get; set; }
    public bool Succeeded { get; set; }

    /// <summary>The error code, for example INVALID_CREDENTIALS or ACCOUNT_LOCKED.</summary>
    public string? FailureReason { get; set; }

    /// <summary>True for the admin login page.</summary>
    public bool AdminLogin { get; set; }
    public string? Ip { get; set; }
    public string? UserAgent { get; set; }
    public DateTime CreatedUtc { get; set; }
}
