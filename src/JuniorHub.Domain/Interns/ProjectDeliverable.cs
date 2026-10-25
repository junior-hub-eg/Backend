using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Interns;

/// <summary>Something the squad's project must deliver, with how far it is (design M3 "Deliverables", 26 Oct 2026).</summary>
public sealed class ProjectDeliverable : Entity
{
    public const int TitleMaxLength = 150;

    private ProjectDeliverable() { }

    public ProjectDeliverable(Guid squadId, string title, int sortOrder)
    {
        title = title?.Trim() ?? "";
        if (title.Length is 0 or > TitleMaxLength) throw new DomainException("TITLE_REQUIRED", "Give the deliverable a title.");
        SquadId = squadId;
        Title = title;
        SortOrder = sortOrder;
    }

    public Guid SquadId { get; private set; }
    public string Title { get; private set; } = "";
    public SquadTaskStatus Status { get; set; } = SquadTaskStatus.ToDo;
    public int SortOrder { get; private set; }
}
