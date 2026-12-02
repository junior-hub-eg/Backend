using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Application.Interns;

public enum RepoPermission
{
    /// <summary>The member works on the repository (GitHub "push").</summary>
    Write,

    /// <summary>The project is completed: read-only (GitHub "pull").</summary>
    Read,
}

public enum RepoAccessOutcome
{
    /// <summary>GitHub sent an invite; the student accepts it.</summary>
    Invited,

    /// <summary>The student already has access (now with the permission asked for).</summary>
    Granted,

    /// <summary>No GitHub App is set up on this server yet.</summary>
    NotConfigured,

    Failed,
}

public sealed record RepoAccessResult(RepoAccessOutcome Outcome, string? Note = null);

/// <summary>
/// Gives a GitHub account access to a repository of the Junior Hub organisation, through the Junior Hub GitHub App
/// (2 Dec 2026). Adding an existing collaborator again only changes the permission.
/// </summary>
public interface IGitHubAccess
{
    Task<RepoAccessResult> GrantAsync(string owner, string repo, string username, RepoPermission permission, CancellationToken cancellationToken);
}

/// <summary>A repository link: https://github.com/{owner}/{repo}[/...].</summary>
public static class GitHubRepo
{
    public static bool TryParse(string? url, out string owner, out string repo)
    {
        owner = repo = "";
        if (!SquadWorkLink.IsValid(WorkLinkKind.GitHub, url)) return false;
        var parts = new Uri(url!.Trim()).AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return false;
        owner = parts[0];
        repo = parts[1].EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? parts[1][..^4] : parts[1];
        return owner.Length > 0 && repo.Length > 0;
    }
}

/// <summary>
/// Brings each GitHub link's access in line with the member's GitHub username and the project: write while it runs,
/// read-only once it is completed. Links of other kinds keep the access the admin marked.
/// </summary>
public sealed class ProjectAccessSync(IGitHubAccess github, IInternsRepository interns, TimeProvider clock)
{
    public async Task SyncAsync(IReadOnlyList<SquadWorkLink> links, RepoPermission permission, CancellationToken cancellationToken)
    {
        var repoLinks = links.Where(l => l.Kind == WorkLinkKind.GitHub).ToList();
        if (repoLinks.Count == 0) return;
        var usernames = await interns.GetGithubUsernamesAsync(repoLinks.Select(l => l.StudentId).Distinct().ToList(), cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;

        foreach (var link in repoLinks)
        {
            if (!GitHubRepo.TryParse(link.Url, out var owner, out var repo))
            {
                link.SetAccess(LinkAccess.Failed, "This is not a repository link (https://github.com/owner/repo).", now);
                continue;
            }
            if (usernames.GetValueOrDefault(link.StudentId) is not { Length: > 0 } username)
            {
                link.SetAccess(LinkAccess.Pending, "Waiting for the student's GitHub username.", now);
                continue;
            }

            var result = await github.GrantAsync(owner, repo, username, permission, cancellationToken);

            var (access, note) = result.Outcome switch
            {
                RepoAccessOutcome.NotConfigured => (LinkAccess.Pending, "GitHub is not connected to Junior Hub yet."),
                RepoAccessOutcome.Failed => (LinkAccess.Failed, result.Note ?? "GitHub refused the invite."),
                _ when permission == RepoPermission.Read => (LinkAccess.ReadOnly, (string?)null),
                RepoAccessOutcome.Invited => (LinkAccess.Invited, $"Invite sent to @{username}."),
                _ => (LinkAccess.Granted, (string?)null),
            };
            link.SetAccess(access, note, now);
        }
    }
}
