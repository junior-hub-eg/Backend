using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Mentorship;

/// <summary>Days the mentor is away (design M6 "Time off", 26 Oct 2026): no session can be booked on them.</summary>
public sealed class MentorTimeOff : Entity
{
    public const int ReasonMaxLength = 120;

    private MentorTimeOff() { }

    public MentorTimeOff(Guid mentorId, DateOnly startDate, DateOnly endDate, string? reason, DateTime createdUtc)
    {
        if (endDate < startDate) throw new DomainException("INVALID_DATES", "The last day comes after the first one.");
        reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (reason?.Length > ReasonMaxLength) throw new DomainException("TEXT_TOO_LONG", $"Keep it under {ReasonMaxLength} characters.");
        MentorId = mentorId;
        StartDate = startDate;
        EndDate = endDate;
        Reason = reason;
        CreatedUtc = createdUtc;
    }

    public Guid MentorId { get; private set; }
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public string? Reason { get; private set; }
    public DateTime CreatedUtc { get; private set; }
    /// <summary>The mentor took it back; the application never deletes rows.</summary>
    public DateTime? RemovedUtc { get; private set; }

    public bool Covers(DateOnly day) => RemovedUtc is null && day >= StartDate && day <= EndDate;

    public void Remove(DateTime nowUtc) => RemovedUtc ??= nowUtc;
}
