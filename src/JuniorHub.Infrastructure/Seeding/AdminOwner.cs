using JuniorHub.Application.Abstractions;
using JuniorHub.Domain.People;
using Microsoft.Extensions.Options;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>The owner is the admin whose email is Seed:Admin:Email.</summary>
internal sealed class AdminOwner(IOptions<SeedOptions> options) : IAdminOwner
{
    public bool IsOwner(string email) =>
        options.Value.Admin?.Email is { Length: > 0 } owner && User.NormalizeEmail(owner) == User.NormalizeEmail(email);
}
