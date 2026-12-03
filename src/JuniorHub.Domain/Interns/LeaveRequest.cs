using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Interns;

/// <summary>
/// A squad member asks for days off (phase D, 1 Dec 2026). The monitor or the admin decides; an approved leave moves the
/// member's open deadlines from its first day on by its length, and no reminders or inactivity alerts are sent during it.
/// </summary>
public sealed class LeaveRequest : Entity
{
    public const int ReasonMaxLength = 500;
    public const int NoteMaxLength = 500;
    public const int MaxDays = 14;

    private LeaveRequest() { }

    public LeaveRequest(Guid squadId, Guid studentId, DateOnly startDate, DateOnly endDate, string reason, DateTime createdUtc)
    {
        reason = reason.Trim();
        if (reason.Length is 0 or > ReasonMaxLength) throw new DomainException("INVALID_LEAVE", $"Give the reason in 1 to {ReasonMaxLength} characters.");
        if (endDate < startDate) throw new DomainException("INVALID_LEAVE", "The leave cannot end before it starts.");
        if (endDate.DayNumber - startDate.DayNumber + 1 > MaxDays) throw new DomainException("INVALID_LEAVE", $"A leave is at most {MaxDays} days.");
        SquadId = squadId;
        StudentId = studentId;
        StartDate = startDate;
        EndDate = endDate;
        Reason = reason;
        CreatedUtc = createdUtc;
    }

    public Guid SquadId { get; private set; }
    public Guid StudentId { get; private set; }
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public string Reason { get; private set; } = "";
    public LeaveStatus Status { get; private set; } = LeaveStatus.Pending;
    public Guid? DecidedById { get; private set; }
    public string? DecisionNote { get; private set; }
    public DateTime? DecidedUtc { get; private set; }
    public DateTime CreatedUtc { get; private set; }

    public int Days => EndDate.DayNumber - StartDate.DayNumber + 1;

    public bool Covers(DateOnly day) => Status == LeaveStatus.Approved && day >= StartDate && day <= EndDate;

    public void Decide(bool approve, Guid deciderId, string? note, DateTime nowUtc)
    {
        if (Status != LeaveStatus.Pending) throw new DomainException("LEAVE_DECIDED", "This leave request was already answered.");
        note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (note is { Length: > NoteMaxLength }) throw new DomainException("TEXT_TOO_LONG", $"Keep it under {NoteMaxLength} characters.");
        Status = approve ? LeaveStatus.Approved : LeaveStatus.Rejected;
        DecidedById = deciderId;
        DecisionNote = note;
        DecidedUtc = nowUtc;
    }

    public void Cancel()
    {
        if (Status != LeaveStatus.Pending) throw new DomainException("LEAVE_DECIDED", "This leave request was already answered.");
        Status = LeaveStatus.Cancelled;
    }
}
