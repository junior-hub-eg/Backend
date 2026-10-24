using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Mentorship;

/// <summary>
/// A recurring weekly time slot when a mentor is available for 45-minute sessions (mentor-dashboard, 24 Oct 2026).
/// DayOfWeek is 0 (Sunday) through 6 (Saturday). StartTime is "HH:mm" (24h format, e.g. "16:00" or "17:30").
/// </summary>
public sealed class MentorSlot : Entity
{
    private MentorSlot() { }

    public MentorSlot(Guid mentorId, DayOfWeek dayOfWeek, string startTime)
    {
        if (string.IsNullOrWhiteSpace(startTime)) throw new ArgumentException("Start time is required.", nameof(startTime));
        MentorId = mentorId;
        DayOfWeek = dayOfWeek;
        StartTime = startTime.Trim();
    }

    public Guid MentorId { get; private set; }
    public DayOfWeek DayOfWeek { get; private set; }
    public string StartTime { get; private set; } = "";
}
