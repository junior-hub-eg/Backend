using System.Security.Claims;
using JuniorHub.Application.Abstractions;
using JuniorHub.Domain.People;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace JuniorHub.Infrastructure.Auth;

/// <summary>
/// Signs student access tokens with HS256. The token carries only the user id and role: no name,
/// email or school, so nothing personal travels in it.
/// </summary>
internal sealed class JwtTokenService(IOptions<JwtOptions> options) : ITokenService
{
    private readonly JsonWebTokenHandler _handler = new();

    public AccessToken CreateAccessToken(User user, DateTime nowUtc)
    {
        var jwt = options.Value;
        var lifetime = TimeSpan.FromMinutes(jwt.AccessTokenMinutes);

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = nowUtc,
            NotBefore = nowUtc,
            Expires = nowUtc + lifetime,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtClaims.Subject, user.Id.ToString()),
                new Claim(JwtClaims.Role, user.Role.ToString()),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            ]),
            SigningCredentials = new SigningCredentials(jwt.Key(), SecurityAlgorithms.HmacSha256),
        });

        return new AccessToken(token, (int)lifetime.TotalSeconds);
    }
}
