using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Administration;

/// <summary>A structured user case maintained by admins for a squad/project.</summary>
public sealed class ProjectUserCase : Entity
{
    private ProjectUserCase() { }
    public ProjectUserCase(Guid createdBy, Guid? squadId, string title, string description, string actor, string? preconditions, string steps, string expectedResult, DateTime createdUtc)
    {
        CreatedBy = createdBy; SquadId = squadId; CreatedUtc = createdUtc;
        Update(title, description, actor, preconditions, steps, expectedResult, "Draft");
    }
    public Guid CreatedBy { get; private set; }
    public Guid? SquadId { get; private set; }
    public string Title { get; private set; } = "";
    public string Description { get; private set; } = "";
    public string Actor { get; private set; } = "";
    public string? Preconditions { get; private set; }
    public string Steps { get; private set; } = "";
    public string ExpectedResult { get; private set; } = "";
    public string Status { get; private set; } = "Draft";
    public DateTime CreatedUtc { get; private set; }
    public DateTime UpdatedUtc { get; private set; }
    public void Update(string title, string description, string actor, string? preconditions, string steps, string expectedResult, string status)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 200) throw new ArgumentException("Title is required (max 200 characters).", nameof(title));
        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length > 4000) throw new ArgumentException("Description is required (max 4000 characters).", nameof(description));
        if (string.IsNullOrWhiteSpace(actor) || actor.Trim().Length > 200) throw new ArgumentException("Actor is required (max 200 characters).", nameof(actor));
        if (string.IsNullOrWhiteSpace(steps) || steps.Trim().Length > 6000) throw new ArgumentException("Steps are required (max 6000 characters).", nameof(steps));
        if (string.IsNullOrWhiteSpace(expectedResult) || expectedResult.Trim().Length > 4000) throw new ArgumentException("Expected result is required (max 4000 characters).", nameof(expectedResult));
        if (preconditions?.Length > 4000) throw new ArgumentOutOfRangeException(nameof(preconditions));
        if (status is not ("Draft" or "Active" or "Archived")) throw new ArgumentException("Status must be Draft, Active or Archived.", nameof(status));
        Title = title.Trim(); Description = description.Trim(); Actor = actor.Trim(); Preconditions = string.IsNullOrWhiteSpace(preconditions) ? null : preconditions.Trim();
        Steps = steps.Trim(); ExpectedResult = expectedResult.Trim(); Status = status; UpdatedUtc = DateTime.UtcNow;
    }
    public void SetSquad(Guid? squadId) => SquadId = squadId;
}
