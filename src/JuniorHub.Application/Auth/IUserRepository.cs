using JuniorHub.Domain.People;

namespace JuniorHub.Application.Auth;

public interface IUserRepository
{
    /// <summary>Finds a user by email; the email is normalised the same way it is stored (DR-01).</summary>
    Task<User?> FindByEmailAsync(string email, CancellationToken cancellationToken);

    Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken);

    void Add(User user);
}
