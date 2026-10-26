using JuniorHub.Application.Interns;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class ProjectsRepository(JuniorHubDbContext db) : IProjectsRepository
{
    public async Task<IReadOnlyList<ProjectRow>> GetAllAsync(CancellationToken cancellationToken) =>
        await RowsAsync(db.Projects.AsNoTracking(), cancellationToken);

    public async Task<ProjectRow?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        (await RowsAsync(db.Projects.AsNoTracking().Where(p => p.Id == id), cancellationToken)).SingleOrDefault();

    public Task<Project?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.Projects.Include(p => p.Links).SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ProjectIdea>> ForLevelAsync(TrackLevel level, CancellationToken cancellationToken)
    {
        var projects = await db.Projects.AsNoTracking().Where(p => p.Level == level).ToListAsync(cancellationToken);
        return projects.Select(p => new ProjectIdea(p.Title, p.Description, Squad.ParseSeats(p.Seats), p.Id)).ToList();
    }

    public async Task<IReadOnlyList<Squad>> GetActiveSquadsAsync(Guid projectId, CancellationToken cancellationToken) =>
        await db.Squads.Where(s => s.ProjectId == projectId && s.ProjectStatus == ProjectStatus.InProgress).ToListAsync(cancellationToken);

    public void Add(Project project) => db.Projects.Add(project);

    public void Remove(Project project) => db.Projects.Remove(project);

    public void RemoveLinks(Project project)
    {
        db.ProjectLinks.RemoveRange(project.Links.ToList());
        project.Links.Clear();
    }

    private async Task<IReadOnlyList<ProjectRow>> RowsAsync(IQueryable<Project> query, CancellationToken cancellationToken)
    {
        // Sorted here: the level is saved as text, and Beginner comes before Advanced.
        var projects = (await query.Include(p => p.Links).ToListAsync(cancellationToken)).OrderBy(p => p.Level).ThenBy(p => p.Title).ToList();
        var ids = projects.Select(p => p.Id).ToList();
        var counts = await db.Squads.AsNoTracking()
            .Where(s => s.ProjectId != null && ids.Contains(s.ProjectId.Value))
            .GroupBy(s => s.ProjectId!.Value)
            .Select(g => new { Id = g.Key, All = g.Count(), Active = g.Count(s => s.ProjectStatus == ProjectStatus.InProgress) })
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        return projects.Select(p => counts.TryGetValue(p.Id, out var c) ? new ProjectRow(p, c.All, c.Active) : new ProjectRow(p, 0, 0)).ToList();
    }
}
