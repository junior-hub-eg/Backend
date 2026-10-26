using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using JuniorHub.Infrastructure.Interns;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>
/// The first projects of the catalog (27 Oct 2026): the ideas of seed/projects.json, and one project for each squad's own
/// project that is not among them, so every squad is linked to a project. After that the admin keeps the catalog.
/// </summary>
public static class ProjectSeed
{
    public const int DurationWeeks = 4;

    /// <summary>
    /// Fills an empty catalog and links the squads; a catalog with projects is the admin's and is left alone. An empty
    /// database is skipped: the demo seed brings the catalog with its squads.
    /// </summary>
    public static async Task<int> EnsureAsync(JuniorHubDbContext db, DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        if (await db.Projects.AnyAsync(cancellationToken) || !await db.Schools.AnyAsync(cancellationToken)) return 0;

        var squads = await db.Squads.Where(s => s.ProjectId == null).ToListAsync(cancellationToken);
        var roles = await db.SquadMembers.AsNoTracking()
            .Select(m => new { m.SquadId, m.Role })
            .ToListAsync(cancellationToken);
        var projects = Build(squads, squad => roles.Where(r => r.SquadId == squad.Id).Select(r => r.Role), nowUtc);

        db.Projects.AddRange(projects);
        await db.SaveChangesAsync(cancellationToken);
        return projects.Count;
    }

    /// <summary>The catalog's projects; each squad without a project is linked to the one with its title and level, new if needed.</summary>
    /// <param name="rolesOf">The roles of a squad's members, the team of a squad formed before seats.</param>
    internal static List<Project> Build(IEnumerable<Squad> squads, Func<Squad, IEnumerable<SquadRole>> rolesOf, DateTime nowUtc)
    {
        var catalog = new ProjectCatalog();
        var projects = Enum.GetValues<TrackLevel>()
            .SelectMany(level => catalog.For(level).Select(idea => New(idea.Title, idea.Description, level, Squad.FormatSeats(idea.Seats), nowUtc)))
            .ToList();

        foreach (var squad in squads.Where(s => s.ProjectId is null))
        {
            var project = projects.FirstOrDefault(p => p.Level == squad.Level && p.Title.Equals(squad.ProjectTitle, StringComparison.OrdinalIgnoreCase));
            if (project is null)
            {
                var seats = squad.Seats.Length > 0
                    ? squad.Seats
                    : Squad.FormatSeats(rolesOf(squad).GroupBy(r => r).ToDictionary(g => g.Key, g => g.Count()));
                project = New(squad.ProjectTitle, squad.ProjectDescription, squad.Level, seats, nowUtc);
                projects.Add(project);
            }
            squad.ProjectId = project.Id;
        }
        return projects;
    }

    /// <summary>The links a squad's project comes with, as the admin prepares them: the chat, the meetings and the design.</summary>
    internal static void AddDemoLinks(Project project)
    {
        (ProjectLinkKind Kind, string Label, string Url)[] links =
        [
            (ProjectLinkKind.Chat, "Squad chat", "https://chat.whatsapp.com/juniorhub-demo"),
            (ProjectLinkKind.Meeting, "Daily standup", "https://meet.google.com/jhd-demo-sqd"),
            (ProjectLinkKind.Figma, "Design file", "https://www.figma.com/design/juniorhub-demo"),
            (ProjectLinkKind.GitHub, "Starter repository", "https://github.com/junior-hub-eg"),
        ];
        foreach (var (link, index) in links.Select((l, i) => (l, i)))
            project.Links.Add(new ProjectLink
            {
                Id = SeedIds.For("project-link", $"{project.Id}:{index}"),
                ProjectId = project.Id,
                Kind = link.Kind,
                Label = link.Label,
                Url = link.Url,
                SortOrder = index + 1,
            });
    }

    private static Project New(string title, string description, TrackLevel level, string seats, DateTime nowUtc) => new()
    {
        Id = SeedIds.For("project", $"{level}:{title}"),
        Title = title,
        Description = description,
        Level = level,
        Seats = seats,
        DurationWeeks = DurationWeeks,
        CreatedUtc = nowUtc,
    };
}
