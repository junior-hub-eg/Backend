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

    /// <summary>
    /// Extra logins for the team, set up like the demo student (see <see cref="SeedAccounts"/>). Set them on the server or with
    /// user-secrets, never in appsettings: Seed__Accounts__0__Email, Seed__Accounts__0__FullName, Seed__Accounts__0__Password.
    /// </summary>
    public List<SeedAccount> Accounts { get; init; } = [];

    /// <summary>
    /// The admin account (see <see cref="AdminAccount"/>). Set it on the server or with user-secrets, never in appsettings:
    /// Seed__Admin__Email, Seed__Admin__Password and, optionally, Seed__Admin__FullName.
    /// </summary>
    public SeedAdmin? Admin { get; init; }
}
