using JuniorHub.Application.Chat;
using JuniorHub.Domain.Enums;
using JuniorHub.Infrastructure.Auth;

namespace JuniorHub.Api.Http;

/// <summary>The person in the access token, whatever their role (the one chat, 27 Oct 2026).</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid Id =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirst(JwtClaims.Subject)?.Value, out var id)
            ? id
            : throw new InvalidOperationException("No signed-in user. The endpoint must require authorization.");

    public UserRole Role =>
        Enum.TryParse<UserRole>(accessor.HttpContext?.User.FindFirst(JwtClaims.Role)?.Value, out var role) ? role : UserRole.Student;
}
