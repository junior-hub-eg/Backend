using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace JuniorHub.Infrastructure.DiscoveryAi;

/// <summary>
/// JH-SRS §6.3: a fresh 5-minute RS256 token for every call to an AI service. Audience discovery-ai for the Discovery AI
/// service; the assistant uses its own key and audience (assistant-ai) through <see cref="AssistantAi.AssistantTokenSigner"/>.
/// </summary>
internal sealed class ServiceTokenSigner : IDisposable
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private readonly string _issuer;
    private readonly string _audience;
    private readonly RSA _rsa = RSA.Create();
    private readonly SigningCredentials _credentials;
    private readonly JsonWebTokenHandler _handler = new();

    public ServiceTokenSigner(IOptions<DiscoveryAiOptions> options)
        : this(options.Value.SigningKeyPem, options.Value.Issuer, options.Value.Audience, DiscoveryAiOptions.SectionName)
    {
    }

    /// <param name="sectionName">The settings section, named in the error when the key is missing.</param>
    internal ServiceTokenSigner(string? signingKeyPem, string issuer, string audience, string sectionName)
    {
        if (string.IsNullOrWhiteSpace(signingKeyPem))
            throw new InvalidOperationException($"{sectionName}:SigningKeyPem is not set. It is needed in Http mode.");

        _issuer = issuer;
        _audience = audience;
        _rsa.ImportFromPem(signingKeyPem.Replace("\\n", "\n"));
        _credentials = new SigningCredentials(new RsaSecurityKey(_rsa), SecurityAlgorithms.RsaSha256);
    }

    public string Create(DateTime nowUtc) => _handler.CreateToken(new SecurityTokenDescriptor
    {
        Issuer = _issuer,
        Audience = _audience,
        IssuedAt = nowUtc,
        NotBefore = nowUtc,
        Expires = nowUtc + Lifetime,
        Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())]),
        SigningCredentials = _credentials,
    });

    public void Dispose() => _rsa.Dispose();
}
