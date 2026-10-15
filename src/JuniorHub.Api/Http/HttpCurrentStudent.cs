using JuniorHub.Application.Abstractions;
using JuniorHub.Infrastructure.Auth;

namespace JuniorHub.Api.Http;

/// <summary>The student in the access token (FR-AUTH-06).</summary>
internal sealed class HttpCurrentStudent(IHttpContextAccessor accessor) : ICurrentStudent
{
    public Guid Id =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirst(JwtClaims.Subject)?.Value, out var id)
            ? id
            : throw new InvalidOperationException("No signed-in student. The endpoint must require authorization.");
}
