using JuniorHub.Application.Abstractions;
using JuniorHub.Infrastructure.Auth;

namespace JuniorHub.Api.Http;

/// <summary>The mentor in the access token: a mentor account's id is the mentor's id.</summary>
internal sealed class HttpCurrentMentor(IHttpContextAccessor accessor) : ICurrentMentor
{
    public Guid Id =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirst(JwtClaims.Subject)?.Value, out var id)
            ? id
            : throw new InvalidOperationException("No signed-in mentor. The endpoint must require the Mentor role.");
}
