namespace JuniorHub.Domain.Enums;

/// <summary>
/// Status of a squad task, in board order. Called TaskStatus in JH-DCS; renamed to avoid
/// clashing with System.Threading.Tasks.TaskStatus. Stored as text, so the name is what matters.
/// </summary>
public enum SquadTaskStatus
{
    ToDo,
    InProgress,
    Review,
    Done
}
