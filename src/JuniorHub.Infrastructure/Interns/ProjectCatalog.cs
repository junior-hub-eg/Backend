using System.Text.Json;
using System.Text.Json.Serialization;
using JuniorHub.Application.Interns;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Infrastructure.Interns;

/// <summary>The project ideas and squad names from the embedded seed/projects.json, read once.</summary>
internal sealed class ProjectCatalog : IProjectCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true, Converters = { new JsonStringEnumConverter() } };
    private readonly Lazy<ProjectsFile> _file = new(() =>
    {
        using var stream = typeof(ProjectCatalog).Assembly.GetManifestResourceStream("seed/projects.json")
            ?? throw new InvalidOperationException("seed/projects.json is not embedded.");
        return JsonSerializer.Deserialize<ProjectsFile>(stream, JsonOptions) ?? throw new InvalidOperationException("projects.json is empty.");
    });

    public IReadOnlyList<ProjectIdea> For(TrackLevel level) =>
        _file.Value.Projects.Where(p => p.Level == level)
            .Select(p => new ProjectIdea(p.Title, p.Description, p.Seats ?? Enum.GetValues<SquadRole>().ToDictionary(r => r, _ => 1)))
            .ToList();

    public IReadOnlyList<string> SquadNames => _file.Value.SquadNames;

    private sealed record ProjectsFile(List<string> SquadNames, List<ProjectContent> Projects);
    private sealed record ProjectContent(TrackLevel Level, string Title, string Description, Dictionary<SquadRole, int>? Seats);
}
