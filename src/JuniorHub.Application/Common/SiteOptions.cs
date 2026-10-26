namespace JuniorHub.Application.Common;

/// <summary>The public website, for links in emails (class invites, 26 Oct 2026). Configurable in the "Site" section.</summary>
public sealed class SiteOptions
{
    public const string SectionName = "Site";

    public string FrontendUrl { get; init; } = "https://junor-hub-front.vercel.app";
}
