using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Administration;

/// <summary>A student's request to move squads; membership is changed only after admin approval.</summary>
public sealed class SquadChangeRequest : Entity
{
    private SquadChangeRequest() { }
    public SquadChangeRequest(Guid studentId, Guid targetSquadId, string? reason, DateTime createdUtc)
    {
        StudentId = studentId; TargetSquadId = targetSquadId; Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(); CreatedUtc = createdUtc; Status = "Pending";
    }
    public Guid StudentId { get; private set; }
    public Guid TargetSquadId { get; private set; }
    public string? Reason { get; private set; }
    public string Status { get; private set; } = "Pending";
    public DateTime CreatedUtc { get; private set; }
    public Guid? ReviewedBy { get; private set; }
    public DateTime? ReviewedUtc { get; private set; }
    public string? ReviewNote { get; private set; }
    public void Review(Guid adminId, bool approve, string? note, DateTime nowUtc)
    {
        if (Status != "Pending") throw new InvalidOperationException("This request has already been reviewed.");
        Status = approve ? "Approved" : "Rejected"; ReviewedBy = adminId; ReviewedUtc = nowUtc; ReviewNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }
}
