using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Application.Interns;

/// <summary>The session page: every squad member with the links their role shares and whether they are ready.</summary>
public sealed class GetWorkLinksHandler(ICurrentStudent currentStudent, IInternsRepository interns)
{
    public async Task<Result<SquadLinksResponse>> HandleAsync(CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (squad is null) return InternsErrors.NoSquad;
        if (!squad.IsProjectRevealed) return InternsErrors.ProjectNotReady;
        return await WorkLinks.ViewAsync(interns, squad, currentStudent.Id, cancellationToken);
    }
}

/// <summary>Decision of 2 Dec 2026: the admin writes the project's links; the student gives their accounts instead.</summary>
public sealed class SaveWorkLinksHandler
{
    public Task<Result<SquadLinksResponse>> HandleAsync(SaveWorkLinksRequest request, CancellationToken cancellationToken) =>
        Task.FromResult<Result<SquadLinksResponse>>(ProjectLinkErrors.LinksByAdmin);
}

internal static class WorkLinks
{
    public static async Task<SquadLinksResponse> ViewAsync(IInternsRepository interns, SquadInfo squad, Guid me, CancellationToken cancellationToken)
    {
        var links = (await interns.GetWorkLinksAsync(squad.Id, cancellationToken)).ToLookup(l => l.StudentId);
        var xp = await interns.GetTotalXpAsync(squad.Members.Select(m => m.StudentId).ToList(), cancellationToken);

        return new SquadLinksResponse(squad.Id, squad.Name, SquadMonitorDto.From(squad.Monitor), squad.Members.Select(m =>
        {
            var kinds = SquadWorkLink.For(m.Role);
            var own = links[m.StudentId].OrderBy(l => l.UpdatedUtc).ThenBy(l => l.Id)
                .Select(l => new WorkLinkDto(l.Kind.ToString(), l.Url, l.Access.ToString(), l.AccessNote)).ToList();
            return new SquadMemberLinksDto(m.StudentId, Names.FirstName(m.FullName), m.FullName, m.PhotoUrl, m.Role.ToString(),
                m.StudentId == me, xp.GetValueOrDefault(m.StudentId), kinds.Select(k => k.ToString()).ToList(), own,
                own.Count > 0);
        }).ToList());
    }
}

/// <param name="Kind">Figma, GitHub, LiveSite, Api, Demo, TestReport, Standup, Grooming or Other (the default).</param>
public sealed record WorkLinkInput(WorkLinkKind? Kind, string? Url);
public sealed record SaveWorkLinksRequest(List<WorkLinkInput>? Links);

/// <param name="Monitor">The mentor who supervises the project, or null.</param>
public sealed record SquadLinksResponse(Guid SquadId, string SquadName, SquadMonitorDto? Monitor, IReadOnlyList<SquadMemberLinksDto> Members);

/// <param name="Kinds">The kinds of link this member's role usually shares (suggestions).</param>
/// <param name="Ready">The member shared at least one link.</param>
public sealed record SquadMemberLinksDto(
    Guid StudentId, string FirstName, string FullName, string? PhotoUrl, string Role, bool IsMe, int TotalXp,
    IReadOnlyList<string> Kinds, IReadOnlyList<WorkLinkDto> Links, bool Ready);

/// <param name="Access">None, Pending, Invited, Granted, ReadOnly or Failed (2 Dec 2026).</param>
public sealed record WorkLinkDto(string Kind, string Url, string Access = "None", string? AccessNote = null);
