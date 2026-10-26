using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Admin;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Application.Interns;

/// <summary>
/// The project page as a PRD (27 Oct 2026): what the project is and why, its goals, users, use cases, requirements,
/// deliverables and acceptance criteria, the links the admin prepared, and the links each teammate submits with their
/// status. Only the squad's members (current or past) see it.
/// </summary>
public sealed class GetMyProjectBriefHandler(
    ICurrentStudent currentStudent,
    IStudentProjectsReader reader,
    IInternsRepository interns,
    IProjectsRepository projects,
    IAdminSquadsRepository squads)
{
    public async Task<Result<ProjectBriefDto>> HandleAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var data = await reader.GetAsync(currentStudent.Id, cancellationToken);
        if (data.Memberships.All(m => m.SquadId != squadId)) return InternsErrors.ProjectNotFound;
        var squad = await interns.GetSquadByIdAsync(squadId, cancellationToken);
        var entity = await interns.GetSquadEntityAsync(squadId, cancellationToken);
        if (squad is null || entity is null) return InternsErrors.ProjectNotFound;

        var project = entity.ProjectId is { } projectId ? (await projects.GetAsync(projectId, cancellationToken))?.Project : null;
        var links = await interns.GetWorkLinksAsync(squadId, cancellationToken);
        var useCases = await squads.GetUseCasesAsync(squadId, cancellationToken);

        var members = squad.Members.Select(m =>
        {
            var mine = links.Where(l => l.StudentId == m.StudentId).ToList();
            var required = project?.RequiredLinksFor(m.Role) ?? SquadWorkLink.For(m.Role);
            // Every link the role submits, shared or not, then the other links the member shared.
            var rows = required.Select(kind => new BriefLinkDto(kind.ToString(), mine.FirstOrDefault(l => l.Kind == kind)?.Url, true))
                .Concat(mine.Where(l => !required.Contains(l.Kind)).Select(l => new BriefLinkDto(l.Kind.ToString(), l.Url, false)))
                .ToList();
            return new BriefMemberDto(m.StudentId, m.FullName, m.PhotoUrl, m.Role.ToString(), m.StudentId == currentStudent.Id,
                rows, m.SubmittedUtc);
        }).ToList();

        var started = squad.ProjectRevealedUtc;
        var due = started is { } s && project is not null ? s.AddDays(project.DurationWeeks * 7) : (DateTime?)null;
        return new ProjectBriefDto(
            squad.Id, squad.Name, squad.ProjectTitle, squad.ProjectDescription, project?.LogoUrl, squad.Level.ToString(),
            squad.ProjectStatus.ToString(), project?.DurationWeeks, Squad.ParseSeats(squad.Seats).Values.Sum(), started, due,
            project?.Problem ?? "",
            Lines(project?.Goals, entity.Goals),
            Lines(project?.TargetUsers),
            Lines(project?.UseCases),
            Lines(project?.Requirements),
            Lines(project?.Deliverables),
            Lines(project?.AcceptanceCriteria),
            entity.TechStack.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            project is null ? [] : ProjectLinkDto.From(project.Links),
            useCases.Select(UseCaseDto.From).ToList(),
            members);
    }

    /// <summary>The project's list, or the squad's own when the project has none.</summary>
    private static IReadOnlyList<string> Lines(string? list, string fallback = "") =>
        Project.Lines(string.IsNullOrWhiteSpace(list) ? fallback : list);
}

/// <param name="TeamSize">The project's seats; 0 for squads formed before seats.</param>
/// <param name="DurationWeeks">Null for squads formed before the catalog.</param>
/// <param name="DueUtc">When the project time ends: the reveal plus its duration.</param>
/// <param name="Problem">The overview: the problem it solves and what it is.</param>
/// <param name="Requirements">User stories, one per item.</param>
/// <param name="Links">The links the admin prepared: chat, meeting, Figma, ...</param>
/// <param name="DetailedUseCases">The squad's use cases the admin wrote in full (actor, steps, acceptance criteria).</param>
/// <param name="Members">Each teammate with the links they submit and whether they handed in their work.</param>
public sealed record ProjectBriefDto(
    Guid SquadId, string SquadName, string Title, string Description, string? LogoUrl, string Level, string Status,
    int? DurationWeeks, int TeamSize, DateTime? StartedUtc, DateTime? DueUtc,
    string Problem, IReadOnlyList<string> Goals, IReadOnlyList<string> TargetUsers, IReadOnlyList<string> UseCases,
    IReadOnlyList<string> Requirements, IReadOnlyList<string> Deliverables, IReadOnlyList<string> AcceptanceCriteria,
    IReadOnlyList<string> TechStack, IReadOnlyList<ProjectLinkDto> Links, IReadOnlyList<UseCaseDto> DetailedUseCases,
    IReadOnlyList<BriefMemberDto> Members);

/// <param name="Links">The links the role submits first (Required), then any others the member shared.</param>
/// <param name="SubmittedUtc">When the member handed in their work; null while they have not.</param>
public sealed record BriefMemberDto(
    Guid StudentId, string FullName, string? PhotoUrl, string Role, bool IsMe, IReadOnlyList<BriefLinkDto> Links, DateTime? SubmittedUtc);

/// <param name="Kind">Figma, GitHub, LiveSite, Api, Demo, TestReport, Standup, Grooming or Other.</param>
/// <param name="Url">Null while a required link is missing.</param>
public sealed record BriefLinkDto(string Kind, string? Url, bool Required);
