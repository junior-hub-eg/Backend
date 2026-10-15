using JuniorHub.Application.Auth.Activation;
using JuniorHub.Domain.People;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class ActivationInviteRepository(JuniorHubDbContext db) : IActivationInviteRepository
{
    public Task<ActivationInvite?> FindByCodeAsync(string code, CancellationToken cancellationToken) =>
        WithStudent().SingleOrDefaultAsync(i => i.Code == code, cancellationToken);

    public Task<ActivationInvite?> FindByLinkTokenAsync(string linkToken, CancellationToken cancellationToken) =>
        WithStudent().SingleOrDefaultAsync(i => i.LinkToken == linkToken, cancellationToken);

    private IQueryable<ActivationInvite> WithStudent() =>
        db.ActivationInvites.Include(i => i.Student).ThenInclude(s => s.User)
            .Include(i => i.Student).ThenInclude(s => s.School);
}
