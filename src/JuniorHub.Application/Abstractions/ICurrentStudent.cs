namespace JuniorHub.Application.Abstractions;

/// <summary>
/// The signed-in student. Student endpoints always work on this student, never on an id from the URL (FR-AUTH-06).
/// </summary>
public interface ICurrentStudent
{
    Guid Id { get; }
}
