using JuniorHub.Application.Abstractions;
using JuniorHub.Infrastructure.Auth;

namespace JuniorHub.Api.Http;

/// <summary>The admin in the access token.</summary>
internal sealed class HttpCurrentAdmin(IHttpContextAccessor accessor) : ICurrentAdmin
{
    public Guid Id =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirst(JwtClaims.Subject)?.Value, out var id)
            ? id
            : throw new InvalidOperationException("No signed-in admin. The endpoint must require the Admin role.");
}
