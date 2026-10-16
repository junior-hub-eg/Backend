using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;

namespace JuniorHub.Application.Hub;

/// <summary>Reads everything the services hub shows, in one round of queries. The hub's rules stay in <see cref="GetHubHandler"/>.</summary>
public interface IHubReader
{
    Task<HubSnapshot?> GetAsync(Guid studentId, CancellationToken cancellationToken);
}

public sealed record HubSnapshot(
    Student Student,
    string FullName,
    ActiveTrackFacts? ActiveTrack,
    MentorFacts? CurrentMentor,
    SquadFacts? Squad,
    SimulationFacts? LastSimulation,
    IReadOnlyList<LinkedLessonFacts> LinkedLessons);

/// <summary>The active track, the student's level in it, and how many of its lessons the student has finished.</summary>
public sealed record ActiveTrackFacts(string Code, string Name, TrackLevel Level, int LessonsDone, int LessonsTotal);

public sealed record MentorFacts(Guid Id, string FullName, string Title, string PhotoUrl);

/// <summary>The student's squad and its active sprint (null when the squad has none).</summary>
public sealed record SquadFacts(Guid Id, string Name, string? SprintName, int TasksDone, int TasksTotal);

public sealed record SimulationFacts(string Role, string CompanyName, int ScorePercent, bool Passed, DateTime CompletedUtc);

/// <summary>
/// A lesson of the active track that links to a school lesson of the student's grade (BR-09), in lesson order.
/// </summary>
public sealed record LinkedLessonFacts(
    Guid LessonId, string LessonTitle, TrackLevel Level, SchoolSubject Subject, string SchoolLessonTitle, bool Done);
