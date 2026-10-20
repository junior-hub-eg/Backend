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
        return await WorkLinks.ViewAsync(interns, squad, currentStudent.Id, cancellationToken);
    }
}

/// <summary>
/// Saves the student's own links: one per kind their role shares. An empty url removes that link. Other kinds and
/// invalid links are refused with VALIDATION_FAILED.
/// </summary>
public sealed class SaveWorkLinksHandler(ICurrentStudent currentStudent, IInternsRepository interns, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<SquadLinksResponse>> HandleAsync(SaveWorkLinksRequest request, CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (squad is null) return InternsErrors.NoSquad;
        var me = squad.Members.Single(m => m.StudentId == currentStudent.Id);
        var allowed = SquadWorkLink.For(me.Role);

        var errors = new Dictionary<string, string[]>();
        var wanted = new Dictionary<WorkLinkKind, string?>();
        foreach (var (link, i) in (request.Links ?? []).Select((l, i) => (l, i)))
        {
            if (link.Kind is not { } kind || !allowed.Contains(kind))
                errors[$"links[{i}].kind"] = [$"Your role shares these links: {string.Join(", ", allowed)}."];
            else if (!string.IsNullOrWhiteSpace(link.Url) && !SquadWorkLink.IsValid(kind, link.Url))
                errors[$"links[{i}].url"] = [kind switch
                {
                    WorkLinkKind.Figma => "Paste a Figma link (https://www.figma.com/...).",
                    WorkLinkKind.GitHub => "Paste a GitHub link (https://github.com/...).",
                    _ => "Paste a full link that starts with https://.",
                }];
            else wanted[kind] = string.IsNullOrWhiteSpace(link.Url) ? null : link.Url;
        }
        if (errors.Count > 0) return Error.Validation(errors);

        var now = clock.GetUtcNow().UtcDateTime;
        var mine = (await interns.GetWorkLinksAsync(squad.Id, cancellationToken)).Where(l => l.StudentId == me.StudentId).ToDictionary(l => l.Kind);
        foreach (var (kind, url) in wanted)
        {
            if (mine.TryGetValue(kind, out var existing))
            {
                if (url is null) interns.Remove(existing);
                else existing.Change(url, now);
            }
            else if (url is not null)
            {
                interns.Add(new SquadWorkLink(squad.Id, me.StudentId, kind, url, now));
            }
        }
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
            var own = links[m.StudentId].Where(l => kinds.Contains(l.Kind)).OrderBy(l => kinds.ToList().IndexOf(l.Kind))
                .Select(l => new WorkLinkDto(l.Kind.ToString(), l.Url)).ToList();
            return new SquadMemberLinksDto(m.StudentId, Names.FirstName(m.FullName), m.FullName, m.PhotoUrl, m.Role.ToString(),
                m.StudentId == me, xp.GetValueOrDefault(m.StudentId), kinds.Select(k => k.ToString()).ToList(), own,
                own.Count == kinds.Count);
        }).ToList());
    }
}

/// <param name="Kind">Figma, GitHub, LiveSite, Api, Demo or TestReport.</param>
public sealed record WorkLinkInput(WorkLinkKind? Kind, string? Url);
public sealed record SaveWorkLinksRequest(List<WorkLinkInput>? Links);

/// <param name="Monitor">The mentor who supervises the project, or null.</param>
public sealed record SquadLinksResponse(Guid SquadId, string SquadName, SquadMonitorDto? Monitor, IReadOnlyList<SquadMemberLinksDto> Members);

/// <param name="Kinds">The links this member's role shares, in order.</param>
/// <param name="Ready">Every link of the role is there.</param>
public sealed record SquadMemberLinksDto(
    Guid StudentId, string FirstName, string FullName, string? PhotoUrl, string Role, bool IsMe, int TotalXp,
    IReadOnlyList<string> Kinds, IReadOnlyList<WorkLinkDto> Links, bool Ready);

public sealed record WorkLinkDto(string Kind, string Url);
