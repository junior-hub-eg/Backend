namespace JuniorHub.Application.Abstractions;

/// <summary>
/// Saves all changes made in one use case as a single transaction. Implemented by the
/// Infrastructure DbContext; the Application layer never sees EF Core.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves like <see cref="SaveChangesAsync"/>, but returns false when another request saved the same unique row first
    /// (two requests of one person joining the same chat at once), or the database chose this save as a deadlock victim.
    /// Everything this request tracked is then dropped, so the caller reads again and finds the other request's row.
    /// </summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken = default);
}
