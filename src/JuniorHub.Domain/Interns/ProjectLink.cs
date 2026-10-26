using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Interns;

/// <summary>A link of a catalog project (27 Oct 2026): the chat, the meeting, the Figma file, ... its squads open.</summary>
public sealed class ProjectLink : Entity
{
    public const int UrlMaxLength = 500;
    public const int LabelMaxLength = 60;
    public const int MaxPerProject = 15;

    public Guid ProjectId { get; set; }
    public ProjectLinkKind Kind { get; set; } = ProjectLinkKind.Other;

    /// <summary>What the squad reads on the link, for example "Daily standup"; empty shows the kind.</summary>
    public string Label { get; set; } = "";

    public required string Url { get; set; }
    public int SortOrder { get; set; }

    /// <summary>An https link; Figma and GitHub links must be on figma.com and github.com.</summary>
    public static bool IsValid(ProjectLinkKind kind, string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || url.Trim().Length > UrlMaxLength) return false;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return false;
        var host = uri.Host.ToLowerInvariant();
        return kind switch
        {
            ProjectLinkKind.Figma => host == "figma.com" || host.EndsWith(".figma.com", StringComparison.Ordinal),
            ProjectLinkKind.GitHub => host == "github.com" || host == "www.github.com",
            _ => true,
        };
    }
}
