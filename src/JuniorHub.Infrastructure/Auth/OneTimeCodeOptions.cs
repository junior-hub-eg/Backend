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
    /// Demo mode only: every code is this value, so the presenter knows it. Never set in Production;
    /// the Api refuses to start if it is.
    /// </summary>
    [RegularExpression(@"^\d{6}$")] public string? DemoCode { get; init; }
}
