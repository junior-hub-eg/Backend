using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Interns;
using JuniorHub.Domain.Learning;

namespace JuniorHub.Application.Hub;

/// <summary>FR-HUB-01 and FR-HUB-03: the services hub after login (US-04, US-06).</summary>
public sealed class GetHubHandler(ICurrentStudent currentStudent, IHubReader reader, TimeProvider clock)
{
    public const string SimulationLabel = "Simulation";

    public async Task<Result<HubResponse>> HandleAsync(CancellationToken cancellationToken)
    {
        var facts = await reader.GetAsync(currentStudent.Id, cancellationToken);
        if (facts is null) return StudentErrors.NotFound;

        return new HubResponse(
            Names.FirstName(facts.FullName),
            facts.Student.TotalXp,
            facts.Student.CurrentStreak(SchoolCalendar.Today(clock)),
            Courses(facts.ActiveTrack),
            new MentorshipStatus(facts.CurrentMentor is { } m ? new MentorCard(m.Id, m.FullName, m.Title, m.PhotoUrl) : null),
            Interns(facts.Squad),
            Recruitment(facts.LastSimulation),
            ThisWeekAtSchool(facts));
    }

    // US-04: "Find your track" when there is no track, otherwise the track and its progress.
    private static CoursesStatus Courses(ActiveTrackFacts? track) => track is null
        ? new CoursesStatus(false, null, null, null, 0)
        : new CoursesStatus(true, new TrackCard(track.Code, track.Name), track.Level.ToString(),
            track.LessonsTotal == 0 ? null : Sprint.CalculateProgressPercent(track.LessonsDone, track.LessonsTotal), track.TrackCount);

    // BR-11: squad progress is done tasks ÷ all tasks in the current sprint.
    private static InternsStatus Interns(SquadFacts? squad) => squad is null
        ? new InternsStatus(null, null)
        : new InternsStatus(new SquadCard(squad.Id, squad.Name),
            squad.SprintName is null ? null : new SprintCard(squad.SprintName,
                Sprint.CalculateProgressPercent(squad.TasksDone, squad.TasksTotal), squad.TasksDone, squad.TasksTotal));

    // BR-12: Recruitment is always labelled Simulation.
    private static RecruitmentStatus Recruitment(SimulationFacts? last) => new(
        true,
        SimulationLabel,
        last is null ? "NotStarted" : "Completed",
        last is null ? null : new SimulationResult(last.Role, last.CompanyName, last.ScorePercent, last.Passed, last.CompletedUtc));

    // FR-HUB-03: the first unfinished linked lesson of the active track, from the student's starting point, or nothing.
    private static SchoolLessonCard? ThisWeekAtSchool(HubSnapshot facts) =>
        facts.ActiveTrack is null ? null
        : LessonPath.FromLevel(facts.LinkedLessons, l => l.Level, facts.ActiveTrack.Level).FirstOrDefault(l => !l.Done) is { } next
            ? new SchoolLessonCard(next.LessonId, next.LessonTitle, next.Subject.ToString(), next.SchoolLessonTitle,
                $"{next.Subject} · {next.SchoolLessonTitle}")
            : null;
}

public sealed record HubResponse(
    string FirstName,
    int TotalXp,
    int StreakDays,
    CoursesStatus Courses,
    MentorshipStatus Mentorship,
    InternsStatus Interns,
    RecruitmentStatus Recruitment,
    SchoolLessonCard? ThisWeekAtSchool);

/// <summary>
/// The track in focus. Level: Beginner, Intermediate or Advanced, where the student starts in it.
/// TrackCount: how many tracks the student is learning at the same time.
/// </summary>
public sealed record CoursesStatus(bool HasTrack, TrackCard? Track, string? Level, decimal? ProgressPercent, int TrackCount);
public sealed record TrackCard(string Code, string Name);
public sealed record MentorshipStatus(MentorCard? Mentor);
public sealed record MentorCard(Guid Id, string FullName, string Title, string PhotoUrl);
public sealed record InternsStatus(SquadCard? Squad, SprintCard? Sprint);
public sealed record SquadCard(Guid Id, string Name);
public sealed record SprintCard(string Name, decimal ProgressPercent, int TasksDone, int TasksTotal);
public sealed record RecruitmentStatus(bool IsSimulation, string Label, string Status, SimulationResult? LastResult);
public sealed record SimulationResult(string Role, string CompanyName, int ScorePercent, bool Passed, DateTime CompletedUtc);
public sealed record SchoolLessonCard(Guid LessonId, string LessonTitle, string Subject, string SchoolLessonTitle, string Label);
