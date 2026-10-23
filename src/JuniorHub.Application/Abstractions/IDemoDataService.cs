namespace JuniorHub.Application.Abstractions;

/// <summary>Loads and resets the demo data (JH-SRS §4.10, JH-DCS §9).</summary>
public interface IDemoDataService
{
    /// <summary>
    /// Brings the database schema up to date and loads the seed data if the database is empty.
    /// Running it again changes nothing (FR-DEMO-01). Returns false when data already existed.
    /// </summary>
    Task<bool> SeedAsync(CancellationToken cancellationToken = default);

    /// <summary>Adds the admin account from the server settings if it is set and missing. Returns true when it was added.</summary>
    Task<bool> EnsureAdminAsync(CancellationToken cancellationToken = default);

    /// <summary>Deletes everything created during the demo and loads the seed again (FR-DEMO-02).</summary>
    Task ResetAsync(CancellationToken cancellationToken = default);
}
