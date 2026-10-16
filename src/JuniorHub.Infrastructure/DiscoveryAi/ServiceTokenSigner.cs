using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace JuniorHub.Infrastructure.DiscoveryAi;

/// <summary>JH-SRS §6.3: a fresh 5-minute RS256 token, audience discovery-ai, for every call to the AI service.</summary>
internal sealed class ServiceTokenSigner : IDisposable
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private readonly DiscoveryAiOptions _options;
    private readonly RSA _rsa = RSA.Create();
    private readonly SigningCredentials _credentials;
    private readonly JsonWebTokenHandler _handler = new();

    public ServiceTokenSigner(IOptions<DiscoveryAiOptions> options)
    {
        _options = options.Value;
        if (string.IsNullOrWhiteSpace(_options.SigningKeyPem))
            throw new InvalidOperationException("DiscoveryAi:SigningKeyPem is not set. It is needed in Http mode.");

        _rsa.ImportFromPem(_options.SigningKeyPem.Replace("\\n", "\n"));
        _credentials = new SigningCredentials(new RsaSecurityKey(_rsa), SecurityAlgorithms.RsaSha256);
    }

    public string Create(DateTime nowUtc) => _handler.CreateToken(new SecurityTokenDescriptor
    {
        Issuer = _options.Issuer,
        Audience = _options.Audience,
        IssuedAt = nowUtc,
        NotBefore = nowUtc,
        Expires = nowUtc + Lifetime,
        Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())]),
        SigningCredentials = _credentials,
    });

    public void Dispose() => _rsa.Dispose();
}
