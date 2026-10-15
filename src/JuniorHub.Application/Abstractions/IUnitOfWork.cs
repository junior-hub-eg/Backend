namespace JuniorHub.Application.Abstractions;

/// <summary>
/// Saves all changes made in one use case as a single transaction. Implemented by the
/// Infrastructure DbContext; the Application layer never sees EF Core.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
