using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;

namespace JuniorHub.Domain.Interns;

/// <summary>A team of students working on one project.</summary>
public sealed class Squad : Entity
{
    public Guid SchoolId { get; set; }
    public School School { get; private set; } = null!;

    /// <summary>For example "Code Hunters".</summary>
    public required string Name { get; set; }

    /// <summary>The catalog project the squad builds (27 Oct 2026); null for squads formed before the catalog.</summary>
    public Guid? ProjectId { get; set; }

    /// <summary>Copied from the project; an edit of the project reaches its squads still in progress, completed ones keep theirs.</summary>
    public required string ProjectTitle { get; set; }
    public required string ProjectDescription { get; set; }

    /// <summary>
    /// The mentor who supervises the project (decision of 21 Oct 2026). Picked at random from the mentors when the
    /// squad is formed, since a squad has every track. Not the students' own mentors.
    /// </summary>
    public Guid? MonitorId { get; set; }

    /// <summary>The level every member finished before joining; the project fits it (decision of 21 Oct 2026).</summary>
    public TrackLevel Level { get; set; } = TrackLevel.Beginner;

    /// <summary>In progress until every member submitted, then in review, then completed by the monitor.</summary>
    public ProjectStatus ProjectStatus { get; set; } = ProjectStatus.InProgress;
    public DateTime? CompletedUtc { get; set; }

    /// <summary>
    /// The seats the project needs, by role, for example "Frontend:2,Backend:1" (decision of 22 Oct 2026). The squad takes
    /// students until every seat is filled; then the project is revealed. Empty for squads formed before seats.
    /// </summary>
    public string Seats { get; set; } = "";

    /// <summary>When the last seat was taken and the cube revealed the project to the squad; null while it waits for members.</summary>
    public DateTime? ProjectRevealedUtc { get; set; }

    /// <summary>The project's goals, one per line (design M3 "Project", 26 Oct 2026).</summary>
    public string Goals { get; set; } = "";

    /// <summary>Comma separated, for example "Next.js,PostgreSQL,Figma".</summary>
    public string TechStack { get; set; } = "";

    public bool IsProjectRevealed => ProjectRevealedUtc is not null;

    /// <summary>
    /// Squad at risk (phase D): since when, and why (comma-separated: BehindSchedule, LateTasks, BlockedTasks,
    /// InactiveMembers). Checked every hour; null when the squad is on track.
    /// </summary>
    public DateTime? AtRiskSinceUtc { get; set; }
    public string? RiskReasons { get; set; }

    public const int DemoVideoUrlMaxLength = 500;

    /// <summary>
    /// The squad's demo video (phase E, 3 Dec 2026): a https link any member adds while the project is in progress. No one
    /// submits before it is there; the monitor watches it in the review and it shows on the members' portfolios.
    /// </summary>
    public string? DemoVideoUrl { get; private set; }
    public Guid? DemoVideoById { get; private set; }
    public DateTime? DemoVideoUtc { get; private set; }

    public void SetDemoVideo(string url, Guid studentId, DateTime nowUtc)
    {
        if (ProjectStatus != ProjectStatus.InProgress)
            throw new DomainException("PROJECT_NOT_IN_PROGRESS", "The demo can only change while the project is in progress.");
        if (!IsValidDemoUrl(url)) throw new DomainException("INVALID_DEMO_URL", "Give a https link to the demo video.");
        (DemoVideoUrl, DemoVideoById, DemoVideoUtc) = (url.Trim(), studentId, nowUtc);
    }

    public static bool IsValidDemoUrl(string? url) =>
        url?.Trim() is { Length: > 0 and <= DemoVideoUrlMaxLength } u
        && Uri.TryCreate(u, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host.Contains('.');

    /// <summary>The seats as role and count, in the order they were written.</summary>
    public IReadOnlyDictionary<SquadRole, int> SeatCounts() => ParseSeats(Seats);

    public static string FormatSeats(IReadOnlyDictionary<SquadRole, int> seats) =>
        string.Join(",", seats.Where(s => s.Value > 0).Select(s => $"{s.Key}:{s.Value}"));

    public static IReadOnlyDictionary<SquadRole, int> ParseSeats(string seats)
    {
        var result = new Dictionary<SquadRole, int>();
        foreach (var part in seats.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var pair = part.Split(':');
            if (pair.Length == 2 && Enum.TryParse<SquadRole>(pair[0], out var role) && int.TryParse(pair[1], out var count) && count > 0)
                result[role] = count;
        }
        return result;
    }

    public ICollection<SquadMember> Members { get; } = new List<SquadMember>();
    public ICollection<Sprint> Sprints { get; } = new List<Sprint>();
}
