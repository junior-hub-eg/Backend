using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Application.Interns;

// ---------- Phase C: what GitHub and Figma tell the platform (decisions of 2 Dec 2026) ----------

/// <summary>One event from a webhook, already checked and read by the API.</summary>
/// <param name="ExternalId">The commit SHA, pull request number, Figma version or comment id.</param>
/// <param name="Actor">The GitHub login or Figma handle.</param>
public sealed record WorkEvent(WorkActivityKind Kind, string ExternalId, string Title, string? Url, string? Actor, DateTime OccurredUtc);

/// <param name="StudentId">Null when the login or handle matches no member.</param>
public sealed record WorkActivityDto(
    Guid Id, string Source, string Kind, string Title, string? Url, string? Actor, Guid? StudentId, string? StudentName,
    int XpAwarded, DateTime OccurredUtc, DateTime CreatedUtc);

/// <param name="XpToday">The XP the student got today from code and design activity (the student's view only).</param>
/// <param name="XpDailyMax">The most such XP a day under the admin's rules; null when a rule has no daily limit.</param>
public sealed record SquadWorkActivityDto(Guid SquadId, IReadOnlyList<WorkActivityDto> Items, int? XpToday = null, int? XpDailyMax = null);

public sealed record WorkActivityRow(ProjectActivity Activity, string? StudentName);

public interface IWorkActivityRepository
{
    /// <summary>Links of this kind whose address contains the text (lower case), with the squad they belong to.</summary>
    Task<IReadOnlyList<SquadWorkLink>> FindLinksAsync(WorkLinkKind kind, string lowerText, CancellationToken cancellationToken);

    /// <summary>The Figma links of squads whose project is not finished (for the scheduled Figma read).</summary>
    Task<IReadOnlyList<string>> ActiveFigmaUrlsAsync(CancellationToken cancellationToken);

    Task<IReadOnlySet<string>> ExistingIdsAsync(Guid squadId, WorkActivitySource source, IReadOnlyList<string> externalIds, CancellationToken cancellationToken);
    void Add(ProjectActivity activity);
    Task<IReadOnlyList<WorkActivityRow>> RecentAsync(Guid squadId, int take, CancellationToken cancellationToken);
    Task<int> XpSinceAsync(Guid studentId, DateTime sinceUtc, CancellationToken cancellationToken);
}

/// <summary>A Figma file link: https://www.figma.com/{design|file|proto|board}/{key}/...</summary>
public static class FigmaFile
{
    public static bool TryParseKey(string? url, out string key)
    {
        key = "";
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri)
            || !uri.Host.EndsWith("figma.com", StringComparison.OrdinalIgnoreCase)) return false;
        var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2 || parts[0] is not ("design" or "file" or "proto" or "board")) return false;
        key = parts[1];
        return key.Length > 0;
    }
}

/// <summary>
/// Records what a webhook reports on every squad whose links point to the repository or file, once per event. The
/// member is the one whose GitHub login (or Figma handle) did it; for Figma, which sends no e-mail, the only member
/// holding that file is taken when no handle matches. XP goes to current members of a project in progress, per the
/// admin's rules and their daily limits.
/// </summary>
public sealed class RecordWorkActivityHandler(
    IWorkActivityRepository activities, IInternsRepository interns, IStudentRepository students, IXpRules xpRules,
    IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<int> GitHubAsync(string owner, string repo, IReadOnlyList<WorkEvent> events, CancellationToken cancellationToken)
    {
        if (owner.Length == 0 || repo.Length == 0 || events.Count == 0) return 0;
        var links = (await activities.FindLinksAsync(WorkLinkKind.GitHub, $"github.com/{owner}/{repo}".ToLowerInvariant(), cancellationToken))
            .Where(l => GitHubRepo.TryParse(l.Url, out var o, out var r)
                && o.Equals(owner, StringComparison.OrdinalIgnoreCase) && r.Equals(repo, StringComparison.OrdinalIgnoreCase))
            .ToList();
        return await RecordAsync(WorkActivitySource.GitHub, links, events, cancellationToken);
    }

    public async Task<int> FigmaAsync(string fileKey, IReadOnlyList<WorkEvent> events, CancellationToken cancellationToken)
    {
        if (fileKey.Length == 0 || events.Count == 0) return 0;
        var links = (await activities.FindLinksAsync(WorkLinkKind.Figma, $"/{fileKey}".ToLowerInvariant(), cancellationToken))
            .Where(l => FigmaFile.TryParseKey(l.Url, out var key) && key == fileKey)
            .ToList();
        return await RecordAsync(WorkActivitySource.Figma, links, events, cancellationToken);
    }

    private async Task<int> RecordAsync(
        WorkActivitySource source, IReadOnlyList<SquadWorkLink> links, IReadOnlyList<WorkEvent> events, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var recorded = 0;
        foreach (var squadLinks in links.GroupBy(l => l.SquadId))
        {
            var squad = await interns.GetSquadByIdAsync(squadLinks.Key, cancellationToken);
            if (squad is null) continue;
            var people = (await interns.GetSquadLinkPeopleAsync(squad.Id, cancellationToken)).Where(p => p.Current).ToList();
            var holders = squadLinks.Select(l => l.StudentId).Distinct().Where(id => people.Any(p => p.StudentId == id)).ToList();
            var seen = await activities.ExistingIdsAsync(squad.Id, source, events.Select(e => e.ExternalId).Distinct().ToList(), cancellationToken);
            var inProgress = squad.ProjectStatus != ProjectStatus.Completed;

            foreach (var e in events.DistinctBy(e => e.ExternalId).Where(e => !seen.Contains(e.ExternalId)))
            {
                var studentId = MemberFor(source, e.Actor, people, holders);
                var activity = new ProjectActivity(squad.Id, studentId, source, e.Kind, e.ExternalId, e.Title, e.Url, e.Actor, e.OccurredUtc, now);
                if (inProgress && studentId is { } id && ReasonFor(e.Kind) is { } reason
                    && await xpRules.PointsAsync(id, reason, cancellationToken) is > 0 and var points
                    && await students.GetWithUserAndSchoolAsync(id, cancellationToken) is { } student)
                {
                    interns.AddXp(student.AwardXp(reason, activity.Id, points, now));
                    activity.RecordXp(points);
                }
                activities.Add(activity);
                recorded++;
            }
        }
        if (recorded > 0) await unitOfWork.SaveChangesAsync(cancellationToken);
        return recorded;
    }

    private static Guid? MemberFor(WorkActivitySource source, string? actor, IReadOnlyList<SquadLinkPerson> people, IReadOnlyList<Guid> holders)
    {
        if (!string.IsNullOrWhiteSpace(actor))
        {
            var name = actor.Trim();
            var match = source == WorkActivitySource.GitHub
                ? people.FirstOrDefault(p => string.Equals(p.GithubUsername, name, StringComparison.OrdinalIgnoreCase))
                : people.FirstOrDefault(p => string.Equals(p.FullName, name, StringComparison.OrdinalIgnoreCase)
                    || (p.FigmaEmail is { } email && string.Equals(email.Split('@')[0], name, StringComparison.OrdinalIgnoreCase)));
            if (match is not null) return match.StudentId;
        }
        return source == WorkActivitySource.Figma && holders.Count == 1 ? holders[0] : null;
    }

    private static XpReason? ReasonFor(WorkActivityKind kind) => kind switch
    {
        WorkActivityKind.Commit => XpReason.CommitPushed,
        WorkActivityKind.PullRequestMerged => XpReason.PullRequestMerged,
        WorkActivityKind.FigmaVersion => XpReason.FigmaVersionSaved,
        _ => null,
    };
}

/// <summary>The squad's code and design activity: the student's own squad, a mentor's squad or any squad for the admin.</summary>
public sealed class GetWorkActivityHandler(
    IWorkActivityRepository activities, IInternsRepository interns, ICurrentStudent currentStudent, ICurrentMentor currentMentor,
    IXpRules xpRules, TimeProvider clock)
{
    public const int Shown = 100;

    private static readonly XpReason[] WorkReasons = [XpReason.CommitPushed, XpReason.PullRequestMerged, XpReason.FigmaVersionSaved];

    public async Task<Result<SquadWorkActivityDto>> MineAsync(CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (squad is null) return InternsErrors.NoSquad;
        var items = await ItemsAsync(squad.Id, cancellationToken);
        var dayStart = SchoolCalendar.ToUtc(SchoolCalendar.Today(clock), TimeOnly.MinValue);
        var xpToday = await activities.XpSinceAsync(currentStudent.Id, dayStart, cancellationToken);
        int? max = 0;
        foreach (var reason in WorkReasons)
        {
            var (points, limit) = await xpRules.RuleAsync(reason, cancellationToken);
            max = points == 0 ? max : limit is { } l && max is { } m ? m + points * l : null;
        }
        return new SquadWorkActivityDto(squad.Id, items, xpToday, max);
    }

    public async Task<Result<SquadWorkActivityDto>> ForSquadAsync(Guid squadId, bool asAdmin, CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadByIdAsync(squadId, cancellationToken);
        if (squad is null || (!asAdmin && squad.Monitor?.Id != currentMentor.Id)) return ProjectLinkErrors.SquadNotFound;
        return new SquadWorkActivityDto(squad.Id, await ItemsAsync(squad.Id, cancellationToken));
    }

    private async Task<IReadOnlyList<WorkActivityDto>> ItemsAsync(Guid squadId, CancellationToken cancellationToken) =>
        (await activities.RecentAsync(squadId, Shown, cancellationToken)).Select(r => new WorkActivityDto(
            r.Activity.Id, r.Activity.Source.ToString(), r.Activity.Kind.ToString(), r.Activity.Title, r.Activity.Url, r.Activity.Actor,
            r.Activity.StudentId, r.StudentName, r.Activity.XpAwarded, r.Activity.OccurredUtc, r.Activity.CreatedUtc)).ToList();
}
