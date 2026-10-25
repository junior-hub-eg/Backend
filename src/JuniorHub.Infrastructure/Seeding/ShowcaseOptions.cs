namespace JuniorHub.Infrastructure.Seeding;

/// <summary>Settings for the showcase data on the live server, in the "Showcase" section (26 Oct 2026).</summary>
public sealed class ShowcaseOptions
{
    public const string SectionName = "Showcase";

    /// <summary>At start-up, add the demo school with its students and their history where it is missing.</summary>
    public bool Enabled { get; init; }

    /// <summary>Real mentor accounts that get demo students, sessions, feedback, messages and squads to monitor.</summary>
    public List<string> MentorEmails { get; init; } = [];
}
