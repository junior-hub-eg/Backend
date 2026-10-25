using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Interns;

/// <summary>The monitor marked the squad late in a sprint, with the reason (design M3, 26 Oct 2026).</summary>
public sealed class SquadDelay : Entity
{
    public const int NoteMaxLength = 500;

    private SquadDelay() { }

    public SquadDelay(Guid squadId, Guid? sprintId, Guid mentorId, DelayReason reason, string? note, DateTime createdUtc)
    {
        note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (note?.Length > NoteMaxLength) throw new DomainException("TEXT_TOO_LONG", $"Keep it under {NoteMaxLength} characters.");
        SquadId = squadId;
        SprintId = sprintId;
        MentorId = mentorId;
        Reason = reason;
        Note = note;
        CreatedUtc = createdUtc;
    }

    public Guid SquadId { get; private set; }
    public Guid? SprintId { get; private set; }
    public Guid MentorId { get; private set; }
    public DelayReason Reason { get; private set; }
    public string? Note { get; private set; }
    public DateTime CreatedUtc { get; private set; }
}
