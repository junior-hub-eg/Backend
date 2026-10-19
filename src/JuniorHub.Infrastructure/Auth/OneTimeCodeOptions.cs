using System.ComponentModel.DataAnnotations;

namespace JuniorHub.Infrastructure.Auth;

/// <summary>Settings for email codes, in the "OneTimeCodes" section.</summary>
public sealed class OneTimeCodeOptions
{
    public const string SectionName = "OneTimeCodes";

    [Range(1, 60)] public int CodeMinutes { get; init; } = 10;
    [Range(1, 10)] public int MaxAttempts { get; init; } = 5;

    /// <summary>Matches the 30-second "Resend in" timer on the Verify page.</summary>
    [Range(0, 600)] public int ResendCooldownSeconds { get; init; } = 30;
    [Range(1, 60)] public int ResetTicketMinutes { get; init; } = 15;

    /// <summary>
    /// Demo mode only: every code is this value, so the presenter knows it. Used only while emails are not really
    /// sent; with SMTP on, every code is random and goes to the student's inbox. Never set in Production.
    /// </summary>
    [RegularExpression(@"^\d{6}$")] public string? DemoCode { get; set; }

    /// <summary>
    /// Temporary, while emails are not reaching students: a code that also confirms a sign-up, next to the emailed one.
    /// Only for EmailConfirmation, never for password reset (anyone who knows an email could take over the account).
    /// Remove it once email delivery works.
    /// </summary>
    [RegularExpression(@"^\d{6}$")] public string? SignupBackupCode { get; set; }
}
