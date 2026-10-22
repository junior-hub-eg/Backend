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

/// <summary>
/// Replaces the student's own links with the list sent: any number up to <see cref="SquadWorkLink.MaxPerMember"/>, of
/// any kind, each an https link (Figma on figma.com, GitHub on github.com). An empty list removes them all.
/// </summary>
public sealed class SaveWorkLinksHandler(ICurrentStudent currentStudent, IInternsRepository interns, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<SquadLinksResponse>> HandleAsync(SaveWorkLinksRequest request, CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (squad is null) return InternsErrors.NoSquad;
        if (!squad.IsProjectRevealed) return InternsErrors.ProjectNotReady;

        var links = (request.Links ?? []).Where(l => !string.IsNullOrWhiteSpace(l.Url)).ToList();
        var errors = new Dictionary<string, string[]>();
        if (links.Count > SquadWorkLink.MaxPerMember) errors["links"] = [$"Share up to {SquadWorkLink.MaxPerMember} links."];
        foreach (var (link, i) in links.Select((l, i) => (l, i)))
        {
            var kind = link.Kind ?? WorkLinkKind.Other;
            if (!SquadWorkLink.IsValid(kind, link.Url))
                errors[$"links[{i}].url"] = [kind switch
                {
                    WorkLinkKind.Figma => "Paste a Figma link (https://www.figma.com/...).",
                    WorkLinkKind.GitHub => "Paste a GitHub link (https://github.com/...).",
                    _ => "Paste a full link that starts with https://.",
                }];
        }
        if (errors.Count > 0) return Error.Validation(errors);

        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var old in (await interns.GetWorkLinksAsync(squad.Id, cancellationToken)).Where(l => l.StudentId == currentStudent.Id))
            interns.Remove(old);
        // One tick apart, so the links keep the order they were sent in.
        foreach (var (link, i) in links.Select((l, i) => (l, i)))
            interns.Add(new SquadWorkLink(squad.Id, currentStudent.Id, link.Kind ?? WorkLinkKind.Other, link.Url!, now.AddTicks(i)));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await WorkLinks.ViewAsync(interns, squad, currentStudent.Id, cancellationToken);
    }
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
                .Select(l => new WorkLinkDto(l.Kind.ToString(), l.Url)).ToList();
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

public sealed record WorkLinkDto(string Kind, string Url);
