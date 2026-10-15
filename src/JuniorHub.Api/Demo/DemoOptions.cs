namespace JuniorHub.Api.Demo;

/// <summary>
/// Demo mode (JH-SRS §1.3, FR-DEMO-03), in the "Demo" section. Off by default; when off, the demo endpoints answer 404.
/// </summary>
public sealed class DemoOptions
{
    public const string SectionName = "Demo";
    public const string KeyHeader = "X-Demo-Key";

    public bool Enabled { get; init; }

    /// <summary>The secret the presenter sends in X-Demo-Key. Never committed: set Demo__Key on the server.</summary>
    public string? Key { get; init; }

    /// <summary>Apply pending migrations and load the seed into an empty database when the API starts.</summary>
    public bool PrepareDatabaseOnStartup { get; init; }
}
