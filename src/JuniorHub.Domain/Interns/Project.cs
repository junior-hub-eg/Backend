using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Interns;

/// <summary>
/// A project of the catalog, apart from the squads (decision of 27 Oct 2026): the admin writes its name, description, logo,
/// level, team and duration. A new squad of the level gets one at random; the squad copies the title and description.
/// </summary>
public sealed class Project : Entity
{
    public const int TitleMaxLength = 120;
    public const int DescriptionMaxLength = 1000;

    /// <summary>An image of up to about 100 KB as a data URL (the admin page shrinks it first), or a link to one.</summary>
    public const int LogoMaxLength = 150_000;

    public required string Title { get; set; }
    public required string Description { get; set; }

    /// <summary>A link (https or a site path) or a data:image URL; null shows the default project picture.</summary>
    public string? LogoUrl { get; set; }

    public TrackLevel Level { get; set; } = TrackLevel.Beginner;

    /// <summary>The team by role, as in <see cref="Squad.Seats"/>, for example "Frontend:2,Backend:1".</summary>
    public string Seats { get; set; } = "";

    /// <summary>How long the squad has to build it.</summary>
    public int DurationWeeks { get; set; } = 4;

    public DateTime CreatedUtc { get; set; }

    // The brief, as a PRD (27 Oct 2026): the squad reads it on the project page. Lists are one item per line.
    public const int TextMaxLength = 2000;
    public const int ListMaxLength = 4000;

    /// <summary>The problem the project solves and what it is, in a few sentences.</summary>
    public string Problem { get; set; } = "";
    public string Goals { get; set; } = "";
    /// <summary>Who uses it, for example "Students" or "The school nurse".</summary>
    public string TargetUsers { get; set; } = "";
    /// <summary>What each user does with it, for example "A student posts a lost item".</summary>
    public string UseCases { get; set; } = "";
    /// <summary>The requirements as user stories, for example "As a student I can ...".</summary>
    public string Requirements { get; set; } = "";
    /// <summary>What the squad hands in at the end.</summary>
    public string Deliverables { get; set; } = "";
    public string AcceptanceCriteria { get; set; } = "";

    /// <summary>
    /// The links each role submits, for example "UIUX:Figma;Frontend:GitHub,LiveSite". A role not written here submits
    /// the links its role usually shares (<see cref="SquadWorkLink.For"/>).
    /// </summary>
    public string RequiredLinks { get; set; } = "";

    /// <summary>The links a member of the role submits.</summary>
    public IReadOnlyList<WorkLinkKind> RequiredLinksFor(SquadRole role) =>
        ParseRequiredLinks(RequiredLinks).TryGetValue(role, out var kinds) ? kinds : SquadWorkLink.For(role);

    public static IReadOnlyDictionary<SquadRole, IReadOnlyList<WorkLinkKind>> ParseRequiredLinks(string value)
    {
        var result = new Dictionary<SquadRole, IReadOnlyList<WorkLinkKind>>();
        foreach (var part in value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var pair = part.Split(':', 2, StringSplitOptions.TrimEntries);
            if (pair.Length != 2 || !Enum.TryParse<SquadRole>(pair[0], out var role) || !Enum.IsDefined(role)) continue;
            var kinds = pair[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(k => Enum.TryParse<WorkLinkKind>(k, out var kind) && Enum.IsDefined(kind) ? kind : (WorkLinkKind?)null)
                .OfType<WorkLinkKind>().Distinct().ToList();
            if (kinds.Count > 0) result[role] = kinds;
        }
        return result;
    }

    public static string FormatRequiredLinks(IReadOnlyDictionary<SquadRole, IReadOnlyList<WorkLinkKind>> links) =>
        string.Join(";", links.Where(l => l.Value.Count > 0).OrderBy(l => l.Key).Select(l => $"{l.Key}:{string.Join(",", l.Value.Distinct())}"));

    /// <summary>A list field as its items, one per line.</summary>
    public static IReadOnlyList<string> Lines(string value) =>
        value.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    /// <summary>The links prepared for its squads (chat, meeting, Figma, ...), in order.</summary>
    public ICollection<ProjectLink> Links { get; } = new List<ProjectLink>();

    /// <summary>How many students the team has, every role together.</summary>
    public int TeamSize => Squad.ParseSeats(Seats).Values.Sum();
}
