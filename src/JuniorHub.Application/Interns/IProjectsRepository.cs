using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Application.Interns;

/// <summary>The project catalog (27 Oct 2026): the projects squads get, apart from the squads.</summary>
public interface IProjectsRepository
{
    /// <summary>Every project, by level then title, with how many squads got it.</summary>
    Task<IReadOnlyList<ProjectRow>> GetAllAsync(CancellationToken cancellationToken);

    Task<ProjectRow?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The project, tracked, or null.</summary>
    Task<Project?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The projects a new squad of the level can get at random.</summary>
    Task<IReadOnlyList<ProjectIdea>> ForLevelAsync(TrackLevel level, CancellationToken cancellationToken);

    /// <summary>The squads still building the project (in progress), tracked.</summary>
    Task<IReadOnlyList<Squad>> GetActiveSquadsAsync(Guid projectId, CancellationToken cancellationToken);

    void Add(Project project);
    void Remove(Project project);

    /// <summary>Deletes the project's links, before it gets its new ones.</summary>
    void RemoveLinks(Project project);
}

/// <param name="Kind">Chat, Meeting, Figma, GitHub, Drive, Docs or Other.</param>
public sealed record ProjectLinkDto(string Kind, string Label, string Url)
{
    public static IReadOnlyList<ProjectLinkDto> From(IEnumerable<ProjectLink> links) =>
        links.OrderBy(l => l.SortOrder).Select(l => new ProjectLinkDto(l.Kind.ToString(), l.Label, l.Url)).ToList();
}

/// <param name="Squads">Every squad that got the project.</param>
/// <param name="ActiveSquads">The squads of them still building it.</param>
public sealed record ProjectRow(Project Project, int Squads, int ActiveSquads);
