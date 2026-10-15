namespace JuniorHub.Infrastructure.Seeding;

/// <summary>Settings for the demo seed, in the "Seed" section.</summary>
public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    /// <summary>
    /// Password of every seeded student account. Never committed: set it with dotnet user-secrets
    /// or the Seed__StudentPassword environment variable.
    /// </summary>
    public string? StudentPassword { get; init; }
}
