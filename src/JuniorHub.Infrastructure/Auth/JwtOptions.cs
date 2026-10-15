using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace JuniorHub.Infrastructure.Auth;

/// <summary>Settings for student access tokens and refresh tokens, in the "Jwt" section.</summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required] public string Issuer { get; init; } = "JuniorHub.Api";
    [Required] public string Audience { get; init; } = "JuniorHub.Web";

    /// <summary>HS256 key, at least 32 bytes (OQ-SRS-01). Never committed: use dotnet user-secrets or Jwt__SigningKey.</summary>
    [Required, MinLength(32)] public string SigningKey { get; init; } = "";

    /// <summary>FR-AUTH-01: 8 hours.</summary>
    [Range(1, 1440)] public int AccessTokenMinutes { get; init; } = 480;

    /// <summary>FR-AUTH-02: 7 days.</summary>
    [Range(1, 30)] public int RefreshTokenDays { get; init; } = 7;

    public SymmetricSecurityKey Key() => new(Encoding.UTF8.GetBytes(SigningKey));

    /// <summary>Used by the Api to validate the tokens this service issues.</summary>
    public TokenValidationParameters ValidationParameters() => new()
    {
        ValidIssuer = Issuer,
        ValidAudience = Audience,
        IssuerSigningKey = Key(),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = JwtClaims.Subject,
        RoleClaimType = JwtClaims.Role,
    };
}

public static class JwtClaims
{
    public const string Subject = "sub";
    public const string Role = "role";
    public const string StudentRole = "Student";
}
