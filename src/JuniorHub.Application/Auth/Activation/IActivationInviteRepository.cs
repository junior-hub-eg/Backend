using JuniorHub.Domain.People;

namespace JuniorHub.Application.Auth.Activation;

public interface IActivationInviteRepository
{
    /// <summary>The invite with its student, the student's user and school loaded.</summary>
    Task<ActivationInvite?> FindByCodeAsync(string code, CancellationToken cancellationToken);

    /// <summary>The invite with its student, the student's user and school loaded.</summary>
    Task<ActivationInvite?> FindByLinkTokenAsync(string linkToken, CancellationToken cancellationToken);
}
