using JuniorHub.Application.Teachers;
using JuniorHub.Infrastructure.Auth;

namespace JuniorHub.Api.Http;

/// <summary>The teacher in the access token.</summary>
internal sealed class HttpCurrentTeacher(IHttpContextAccessor accessor) : ICurrentTeacher
{
    public Guid Id =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirst(JwtClaims.Subject)?.Value, out var id)
            ? id
            : throw new InvalidOperationException("No signed-in teacher. The endpoint must require the Teacher role.");
}
