using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Interns;

/// <summary>
/// The monitor proposes a new end date for the squad's sprint (design M3 "Propose date change", 26 Oct 2026); the admin
/// approves it, which moves the sprint's end date, or rejects it.
/// </summary>
public sealed class SprintDateChangeRequest : Entity
{
    public const int ReasonMaxLength = 500;

    private SprintDateChangeRequest() { }

    public SprintDateChangeRequest(Guid squadId, Guid sprintId, Guid mentorId, DateOnly currentEndDate, DateOnly proposedEndDate, string reason, DateTime createdUtc)
    {
        reason = reason?.Trim() ?? "";
        if (reason.Length is 0 or > ReasonMaxLength) throw new DomainException("REASON_REQUIRED", "Say why the date should change.");
        if (proposedEndDate == currentEndDate) throw new DomainException("SAME_DATE", "Pick a different date.");
        SquadId = squadId;
        SprintId = sprintId;
        MentorId = mentorId;
        CurrentEndDate = currentEndDate;
        ProposedEndDate = proposedEndDate;
        Reason = reason;
        CreatedUtc = createdUtc;
    }

    public Guid SquadId { get; private set; }
    public Guid SprintId { get; private set; }
    public Guid MentorId { get; private set; }
    public DateOnly CurrentEndDate { get; private set; }
    public DateOnly ProposedEndDate { get; private set; }
    public string Reason { get; private set; } = "";
    public RequestStatus Status { get; private set; } = RequestStatus.Pending;
    public DateTime CreatedUtc { get; private set; }
    public DateTime? DecidedUtc { get; private set; }
    public string? DecisionNote { get; private set; }

    public bool IsPending => Status == RequestStatus.Pending;

    public void Approve(DateTime nowUtc) => Decide(RequestStatus.Approved, null, nowUtc);

    public void Reject(string? note, DateTime nowUtc) => Decide(RequestStatus.Rejected, note, nowUtc);

    private void Decide(RequestStatus status, string? note, DateTime nowUtc)
    {
        if (!IsPending) throw new DomainException("REQUEST_ALREADY_DECIDED", "This request was already decided.");
        Status = status;
        DecisionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        DecidedUtc = nowUtc;
    }
}
