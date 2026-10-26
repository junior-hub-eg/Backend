using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Platform;

/// <summary>
/// An admin's, mentor's or teacher's report by email (26 Oct 2026): weekly on a day of the week or monthly on a day of
/// the month, at 08:00 Cairo time, in English or Arabic. One per user.
/// </summary>
public sealed class ReportSchedule : Entity
{
    public const int MinDayOfMonth = 1;
    public const int MaxDayOfMonth = 28;

    private ReportSchedule() { }

    public ReportSchedule(Guid userId, string language, DateTime nowUtc)
    {
        UserId = userId;
        Language = NormalizeLanguage(language);
        CreatedUtc = nowUtc;
        UpdatedUtc = nowUtc;
    }

    public Guid UserId { get; private set; }
    public bool Enabled { get; private set; }
    public ReportFrequency Frequency { get; private set; } = ReportFrequency.Weekly;

    /// <summary>0 = Sunday ... 6 = Saturday, for weekly reports.</summary>
    public int DayOfWeek { get; private set; }

    /// <summary>1 to 28, for monthly reports (every month has it).</summary>
    public int DayOfMonth { get; private set; } = MinDayOfMonth;

    /// <summary>"en" or "ar".</summary>
    public string Language { get; private set; } = "en";

    public DateTime? LastSentUtc { get; private set; }
    public DateTime CreatedUtc { get; private set; }
    public DateTime UpdatedUtc { get; private set; }

    public void Change(bool enabled, ReportFrequency frequency, int dayOfWeek, int dayOfMonth, string language, DateTime nowUtc)
    {
        if (dayOfWeek is < 0 or > 6) throw new ArgumentOutOfRangeException(nameof(dayOfWeek));
        if (dayOfMonth is < MinDayOfMonth or > MaxDayOfMonth) throw new ArgumentOutOfRangeException(nameof(dayOfMonth));
        Enabled = enabled;
        Frequency = frequency;
        DayOfWeek = dayOfWeek;
        DayOfMonth = dayOfMonth;
        Language = NormalizeLanguage(language);
        UpdatedUtc = nowUtc;
    }

    public void MarkSent(DateTime nowUtc) => LastSentUtc = nowUtc;

    public static string NormalizeLanguage(string? language) => language?.Trim().ToLowerInvariant() == "ar" ? "ar" : "en";
}
