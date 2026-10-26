using JuniorHub.Domain.Learning;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Learning;
using JuniorHub.Application.Mentorship;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Application.Interns;

/// <summary>
/// The project ideas of seed/projects.json, which fill the catalog the first time (the squads now get their project from
/// <see cref="IProjectsRepository"/>), and the names new squads can take.
/// </summary>
public interface IProjectCatalog
{
    IReadOnlyList<ProjectIdea> For(TrackLevel level);
    IReadOnlyList<string> SquadNames { get; }
}

/// <param name="Seats">How many students of each role the project needs (decision of 22 Oct 2026).</param>
/// <param name="Id">The catalog project, or null for an idea of the seed file.</param>
public sealed record ProjectIdea(string Title, string Description, IReadOnlyDictionary<SquadRole, int> Seats, Guid? Id = null);

/// <param name="Members">Each member's role.</param>
/// <param name="Seats">The project's seats, as in <see cref="Squad.Seats"/>.</param>
public sealed record OpenSquadInfo(Guid Id, IReadOnlyList<SquadRole> Members, string Seats);

internal static class LevelProgress
{
    /// <summary>
    /// Decisions of 21 Oct 2026: the Internship opens when the student finished the first course of the track in focus
    /// (each of its levels Done, or Skipped below the student's level). A track with no course yet needs the track quiz.
    /// Done and Total count the course's levels.
    /// </summary>
    public static async Task<LevelProgressDto?> ForAsync(
        ILearningRepository learning, CourseAccess access, Guid studentId, Guid? focusTrackId, CancellationToken cancellationToken)
    {
        if (focusTrackId is not { } trackId) return null;
        var track = (await learning.GetTracksAsync(cancellationToken)).Single(t => t.Id == trackId);
        var state = await access.ForTrackAsync(studentId, trackId, track.Code, track.Name, cancellationToken);
        var level = state.StudentLevel.ToString();

        var first = state.Modules.Select((m, i) => (m, i)).FirstOrDefault(c => c.m.Lessons.Count > 0);
        if (first.m is null)
        {
            var passed = await learning.HasPassedTrackQuizAsync(studentId, trackId, cancellationToken);
            return new LevelProgressDto(track.Code, track.Name, level, passed ? 1 : 0, 1, passed ? 100 : 0, passed, "TrackQuiz");
        }

        var levels = state.Results[first.i].Levels;
        var done = levels.Count(s => s is LevelStatus.Done or LevelStatus.Skipped);
        return new LevelProgressDto(track.Code, track.Name, level, done, levels.Count, done * 100 / levels.Count, done == levels.Count,
            "Course", first.m.Title);
    }

    public static SquadRole RoleFor(string trackCode) => trackCode.ToUpperInvariant() switch
    {
        "FRONTEND" => SquadRole.Frontend,
        "BACKEND" => SquadRole.Backend,
        "UIUX" => SquadRole.UIUX,
        "AI" => SquadRole.AI,
        "TESTING" => SquadRole.Testing,
        "DATA" => SquadRole.Data,
        "MOBILE" => SquadRole.Mobile,
        _ => SquadRole.Gaming,
    };
}

/// <summary>Whether the Internship is open: the student is in a squad, or finished their level (the progress to it).</summary>
public sealed class GetInternshipAccessHandler(
    ICurrentStudent currentStudent, IInternsRepository interns, ILearningRepository learning, IStudentRepository students, CourseAccess access)
{
    public async Task<Result<InternshipAccessDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;

        var squad = await interns.GetSquadAsync(student.Id, cancellationToken);
        var inSquad = squad is not null;
        var level = await LevelProgress.ForAsync(learning, access, student.Id, student.ActiveTrackId, cancellationToken);

        // The project the monitor approved last, so the student sees the review and their new level.
        LastProjectDto? last = null;
        if (await interns.GetLastCompletedSquadIdAsync(student.Id, cancellationToken) is { } lastId
            && await interns.GetSquadByIdAsync(lastId, cancellationToken) is { } done)
        {
            var review = (await interns.GetReviewsAsync(done.Id, cancellationToken)).FirstOrDefault(r => r.Decision == ReviewDecision.Approved);
            last = new LastProjectDto(done.Name, done.ProjectTitle, done.Level.ToString(), review?.Feedback, review?.MonitorName, review?.CreatedUtc);
        }
        return new InternshipAccessDto(inSquad, inSquad || level?.Complete == true, level, last, squad?.IsProjectRevealed ?? false);
    }
}

/// <summary>
/// Decisions of 21 and 22 Oct 2026: a student who finished their level joins a squad at random in the same school,
/// at the same level, that still has a free seat for their role. Without one, a new squad is formed with a random name,
/// a random monitor and a random project of that level from the catalog (27 Oct 2026), which stays hidden: the project lists the seats it needs. When
/// the last seat is taken the project is revealed to the whole squad (the cube) and its first sprint starts.
/// </summary>
public sealed class JoinSquadHandler(
    ICurrentStudent currentStudent,
    IInternsRepository interns,
    ILearningRepository learning,
    IMentorshipRepository mentorship,
    IStudentRepository students,
    IProjectCatalog catalog,
    IProjectsRepository catalogProjects,
    IUnitOfWork unitOfWork,
    ILiveUpdates live,
    TimeProvider clock, CourseAccess access)
{
    public const int SprintDays = 14;

    public async Task<Result<SquadResponse>> HandleAsync(CancellationToken cancellationToken)
    {
        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;
        if (await interns.GetSquadAsync(student.Id, cancellationToken) is not null) return InternsErrors.AlreadyInSquad;

        var progress = await LevelProgress.ForAsync(learning, access, student.Id, student.ActiveTrackId, cancellationToken);
        if (progress is not { Complete: true }) return InternsErrors.LevelNotComplete;
        var level = Enum.Parse<TrackLevel>(progress.Level);
        var role = LevelProgress.RoleFor(progress.TrackCode);
        var schoolId = student.SchoolId ?? await interns.GetAnySchoolIdAsync(cancellationToken);
        if (schoolId is null) return InternsErrors.NoSquadAvailable;

        var now = clock.GetUtcNow().UtcDateTime;
        var open = (await interns.GetOpenSquadsAsync(schoolId.Value, level, cancellationToken))
            .Where(s => s.Members.Count(r => r == role) < Squad.ParseSeats(s.Seats).GetValueOrDefault(role))
            .ToList();
        Guid squadId;
        if (open.Count > 0) squadId = open[Random.Shared.Next(open.Count)].Id;
        else if (await FormSquadAsync(schoolId.Value, level, role, cancellationToken) is { } formed) squadId = formed;
        else return InternsErrors.NoSquadAvailable;

        interns.Add(new SquadMember { SquadId = squadId, StudentId = student.Id, Role = role, JoinedUtc = now });
        interns.AddActivity(new ActivityEvent(student.Id, student.SchoolId, ActivityType.SquadJoined, "Joined a squad", squadId, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        // The last seat: reveal the project and start the first sprint.
        var squad = (await interns.GetSquadAsync(student.Id, cancellationToken))!;
        var seats = SquadSeats.Of(squad);
        if (!squad.IsProjectRevealed && seats.All(s => s.Filled >= s.Needed))
        {
            var entity = (await interns.GetSquadEntityAsync(squadId, cancellationToken))!;
            entity.ProjectRevealedUtc = now;
            var today = SchoolCalendar.Today(clock);
            interns.Add(new Sprint { SquadId = squadId, Name = "Sprint 01", StartDate = today, EndDate = today.AddDays(SprintDays - 1), Status = SprintStatus.Active });
            await unitOfWork.SaveChangesAsync(cancellationToken);
            squad = (await interns.GetSquadAsync(student.Id, cancellationToken))!;
        }

        await live.SquadUpdatedAsync(squadId,
            new SquadUpdatedEvent(squadId, squad.Members.Count, seats.Sum(s => s.Needed), squad.IsProjectRevealed), cancellationToken);
        return GetSquadHandler.ToResponse(squad, student.Id);
    }

    /// <returns>The new squad, or null when no project of the level needs the role.</returns>
    private async Task<Guid?> FormSquadAsync(Guid schoolId, TrackLevel level, SquadRole role, CancellationToken cancellationToken)
    {
        var projects = (await catalogProjects.ForLevelAsync(level, cancellationToken)).Where(p => p.Seats.GetValueOrDefault(role) > 0).ToList();
        if (projects.Count == 0) return null;
        var project = projects[Random.Shared.Next(projects.Count)];

        var taken = (await interns.GetSquadNamesAsync(schoolId, cancellationToken)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var names = catalog.SquadNames.Where(n => !taken.Contains(n)).ToList();
        var name = names.Count > 0 ? names[Random.Shared.Next(names.Count)] : $"Squad {taken.Count + 1}";
        var monitors = await mentorship.GetMentorsAsync(null, cancellationToken);

        var squad = new Squad
        {
            SchoolId = schoolId,
            Name = name,
            ProjectId = project.Id,
            ProjectTitle = project.Title,
            ProjectDescription = project.Description,
            Seats = Squad.FormatSeats(project.Seats),
            Level = level,
            MonitorId = monitors.Count > 0 ? monitors[Random.Shared.Next(monitors.Count)].Id : null,
        };
        interns.Add(squad);
        return squad.Id;
    }
}

/// <summary>A student writes a task for themselves in the active sprint; it starts in To Do.</summary>
public sealed class CreateTaskHandler(ICurrentStudent currentStudent, IInternsRepository interns, IUnitOfWork unitOfWork, ILiveUpdates live, TimeProvider clock)
{
    public const int TitleMaxLength = 200;

    public async Task<Result<TaskDto>> HandleAsync(CreateTaskRequest request, CancellationToken cancellationToken)
    {
        var title = request.Title?.Trim() ?? "";
        if (title.Length is 0 or > TitleMaxLength)
            return Error.Validation(new Dictionary<string, string[]> { ["title"] = [$"Write the task in 1 to {TitleMaxLength} characters."] });
        var points = request.StoryPoints ?? 1;
        if (points is < 1 or > 13) return Error.Validation(new Dictionary<string, string[]> { ["storyPoints"] = ["Story points are 1 to 13."] });

        var squad = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (squad is null) return InternsErrors.NoSquad;
        if (!squad.IsProjectRevealed) return InternsErrors.ProjectNotReady;
        var sprint = await interns.GetActiveSprintAsync(squad.Id, cancellationToken);
        if (sprint is null) return InternsErrors.NoActiveSprint;

        var now = clock.GetUtcNow().UtcDateTime;
        var task = new SquadTask
        {
            SprintId = sprint.Id,
            AssigneeStudentId = currentStudent.Id,
            Title = title,
            StoryPoints = points,
            SortOrder = sprint.Tasks.Count + 1,
            UpdatedUtc = now,
        };
        interns.Add(task);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var (done, total) = await interns.CountTasksAsync(sprint.Id, cancellationToken);
        await live.TaskUpdatedAsync(squad.Id,
            new TaskUpdatedEvent(task.Id, task.Status.ToString(), task.AssigneeStudentId,
                new SprintProgressDto(Sprint.CalculateProgressPercent(done, total), done, total)), cancellationToken);

        var me = squad.Members.Single(m => m.StudentId == currentStudent.Id);
        return new TaskDto(task.Id, task.Title, task.Status.ToString(), task.StoryPoints,
            new TaskAssigneeDto(me.StudentId, Names.FirstName(me.FullName), me.PhotoUrl, me.Role.ToString()), true);
    }
}

public sealed record CreateTaskRequest(string? Title, int? StoryPoints);

/// <param name="Basis">Course (the levels of the track's first course) or TrackQuiz (a track with no course yet).</param>
/// <param name="CourseTitle">The first course, for example HTML, when Basis is Course.</param>
public sealed record LevelProgressDto(
    string TrackCode, string TrackName, string Level, int Done, int Total, int Percent, bool Complete, string Basis, string? CourseTitle = null);

/// <param name="Open">The student can open the Internship (in a squad, or the level is finished).</param>
/// <param name="LastProject">The last project the monitor approved, or null.</param>
/// <param name="ProjectRevealed">The squad's project is revealed, so the Internship dashboard is open (decision of 22 Oct 2026).</param>
public sealed record InternshipAccessDto(bool InSquad, bool Open, LevelProgressDto? Level, LastProjectDto? LastProject = null, bool ProjectRevealed = false);

/// <param name="Level">The level the project was for (the student has moved up from it).</param>
public sealed record LastProjectDto(string SquadName, string ProjectTitle, string Level, string? Feedback, string? MonitorName, DateTime? ApprovedUtc);
