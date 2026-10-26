using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Application.Interns;

/// <summary>Everything the My Projects pages need about a student's squads, current and past, read in one go.</summary>
public interface IStudentProjectsReader
{
    Task<StudentProjectsData> GetAsync(Guid studentId, CancellationToken cancellationToken);
}

public sealed record StudentProjectsData(
    IReadOnlyList<ProjectMembershipRow> Memberships,
    IReadOnlyList<ProjectSprintRow> Sprints,
    IReadOnlyList<ProjectTaskRow> Tasks,
    IReadOnlyList<ProjectMonitorRow> Monitors,
    IReadOnlyList<ProjectLinkRow> MyLinks,
    IReadOnlyList<CatalogLinkRow>? ProjectLinks = null);

public sealed record CatalogLinkRow(Guid ProjectId, ProjectLinkDto Link);

public sealed record ProjectMembershipRow(
    Guid SquadId, string SquadName, string ProjectTitle, string ProjectDescription, ProjectStatus Status, TrackLevel Level,
    SquadRole Role, DateTime JoinedUtc, DateTime? LeftUtc, DateTime? CompletedUtc, Guid? MonitorId,
    string? LogoUrl = null, int? DurationWeeks = null, Guid? ProjectId = null);

public sealed record ProjectSprintRow(Guid Id, Guid SquadId, string Name, DateOnly StartDate, DateOnly EndDate, SprintStatus Status);

public sealed record ProjectTaskRow(Guid Id, Guid SquadId, Guid SprintId, string Title, SquadTaskStatus Status, int StoryPoints, Guid? AssigneeStudentId);

public sealed record ProjectMonitorRow(Guid Id, string FullName, string Title, string TrackCode, string PhotoUrl, string Skills);

public sealed record ProjectLinkRow(Guid SquadId, WorkLinkKind Kind, string Url);

/// <summary>My Projects: the current project first, then the past ones (squads left when their project was completed).</summary>
public sealed class GetMyProjectsHandler(ICurrentStudent currentStudent, IStudentProjectsReader reader)
{
    public async Task<Result<MyProjectsDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var data = await reader.GetAsync(currentStudent.Id, cancellationToken);
        var projects = data.Memberships
            .OrderByDescending(m => m.LeftUtc is null).ThenByDescending(m => m.JoinedUtc)
            .Select(m => StudentProjects.Summary(m, data, currentStudent.Id))
            .ToList();
        return new MyProjectsDto(projects.FirstOrDefault(p => p.IsCurrent), projects);
    }
}

/// <summary>One of the student's projects: its sprint, the student's tasks and the squad's progress. Other squads are not found.</summary>
public sealed class GetMyProjectHandler(ICurrentStudent currentStudent, IStudentProjectsReader reader, TimeProvider clock)
{
    public async Task<Result<ProjectDetailDto>> HandleAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var data = await reader.GetAsync(currentStudent.Id, cancellationToken);
        var membership = data.Memberships.Where(m => m.SquadId == squadId).OrderByDescending(m => m.JoinedUtc).FirstOrDefault();
        if (membership is null) return InternsErrors.ProjectNotFound;

        var sprints = data.Sprints.Where(s => s.SquadId == squadId).ToList();
        var tasks = data.Tasks.Where(t => t.SquadId == squadId).ToList();
        var sprint = sprints.FirstOrDefault(s => s.Status == SprintStatus.Active) ?? sprints.OrderByDescending(s => s.EndDate).FirstOrDefault();

        ProjectSprintDto? sprintDto = null;
        if (sprint is not null)
        {
            var inSprint = tasks.Where(t => t.SprintId == sprint.Id).ToList();
            var done = inSprint.Where(t => t.Status == SquadTaskStatus.Done).ToList();
            sprintDto = new ProjectSprintDto(sprint.Name, sprint.StartDate, sprint.EndDate,
                Math.Max(0, sprint.EndDate.DayNumber - SchoolCalendar.Today(clock).DayNumber),
                done.Count, inSprint.Count, done.Sum(t => t.StoryPoints), inSprint.Sum(t => t.StoryPoints));
        }

        var sprintNames = sprints.ToDictionary(s => s.Id, s => s.Name);
        var myTasks = tasks.Where(t => t.AssigneeStudentId == currentStudent.Id)
            .OrderBy(t => t.Status == SquadTaskStatus.Done).ThenBy(t => t.Title)
            .Select(t => new ProjectTaskDto(t.Id, t.Title, t.Status.ToString(), t.StoryPoints, sprintNames.GetValueOrDefault(t.SprintId, "")))
            .ToList();

        return new ProjectDetailDto(StudentProjects.Summary(membership, data, currentStudent.Id), sprintDto, myTasks);
    }
}

internal static class StudentProjects
{
    public static ProjectSummaryDto Summary(ProjectMembershipRow m, StudentProjectsData data, Guid studentId)
    {
        var tasks = data.Tasks.Where(t => t.SquadId == m.SquadId).ToList();
        var done = tasks.Count(t => t.Status == SquadTaskStatus.Done);
        var isCurrent = m.LeftUtc is null;
        // A squad the student left was completed (members leave when the monitor approves the project).
        var status = isCurrent ? m.Status : ProjectStatus.Completed;
        var progress = status == ProjectStatus.Completed ? 100 : tasks.Count == 0 ? 0 : (int)Math.Round(100.0 * done / tasks.Count);
        var monitor = data.Monitors.FirstOrDefault(x => x.Id == m.MonitorId);

        return new ProjectSummaryDto(
            m.SquadId, m.ProjectTitle, m.ProjectDescription, m.SquadName, status.ToString(), m.Role.ToString(), m.Level.ToString(),
            m.JoinedUtc, m.LeftUtc ?? (status == ProjectStatus.Completed ? m.CompletedUtc : null), isCurrent,
            progress, done, tasks.Count, tasks.Count(t => t.AssigneeStudentId == studentId && t.Status == SquadTaskStatus.Done),
            data.MyLinks.Where(l => l.SquadId == m.SquadId).Select(l => new WorkLinkDto(l.Kind.ToString(), l.Url)).ToList(),
            monitor is null ? null : new ProjectMonitorDto(monitor.Id, monitor.FullName, monitor.Title, monitor.TrackCode, monitor.PhotoUrl,
                monitor.Skills.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)),
            m.LogoUrl, m.DurationWeeks,
            (data.ProjectLinks ?? []).Where(l => l.ProjectId == m.ProjectId).Select(l => l.Link).ToList());
    }
}

/// <param name="Current">The project the student works on now, or null when they are in no squad.</param>
/// <param name="Projects">Every project, the current one first.</param>
public sealed record MyProjectsDto(ProjectSummaryDto? Current, IReadOnlyList<ProjectSummaryDto> Projects);

/// <param name="Id">The squad's id: one project per squad.</param>
/// <param name="Status">InProgress, InReview or Completed.</param>
/// <param name="EndedUtc">Null while the project is not completed.</param>
/// <param name="TasksDone">Done tasks of the whole squad, in every sprint.</param>
/// <param name="MyTasksDone">Done tasks assigned to the student.</param>
/// <param name="Links">The student's own work links in this project.</param>
/// <param name="Monitor">The mentor who supervises the project, not the student's own mentor.</param>
/// <param name="LogoUrl">The catalog project's logo, or null.</param>
/// <param name="DurationWeeks">The catalog project's duration; null for squads formed before the catalog.</param>
/// <param name="ProjectLinks">The links the admin prepared with the project: chat, meeting, Figma, ...</param>
public sealed record ProjectSummaryDto(
    Guid Id, string Title, string Description, string SquadName, string Status, string Role, string Level,
    DateTime StartedUtc, DateTime? EndedUtc, bool IsCurrent, int ProgressPercent, int TasksDone, int TasksTotal, int MyTasksDone,
    IReadOnlyList<WorkLinkDto> Links, ProjectMonitorDto? Monitor, string? LogoUrl = null, int? DurationWeeks = null,
    IReadOnlyList<ProjectLinkDto>? ProjectLinks = null);

public sealed record ProjectMonitorDto(Guid Id, string FullName, string Title, string TrackCode, string PhotoUrl, IReadOnlyList<string> Skills);

/// <param name="Sprint">The active sprint, or the last one.</param>
/// <param name="MyTasks">The student's tasks in every sprint, open ones first.</param>
public sealed record ProjectDetailDto(ProjectSummaryDto Project, ProjectSprintDto? Sprint, IReadOnlyList<ProjectTaskDto> MyTasks);

public sealed record ProjectSprintDto(
    string Name, DateOnly StartDate, DateOnly EndDate, int DaysLeft, int TasksDone, int TasksTotal, int StoryPointsDone, int StoryPointsTotal);

/// <param name="Status">ToDo, InProgress, Review or Done.</param>
public sealed record ProjectTaskDto(Guid Id, string Title, string Status, int StoryPoints, string SprintName);
