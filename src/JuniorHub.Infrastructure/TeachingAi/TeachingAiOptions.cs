using System.ComponentModel.DataAnnotations;
using JuniorHub.Infrastructure.DiscoveryAi;
using Microsoft.Extensions.Options;

namespace JuniorHub.Infrastructure.TeachingAi;

public enum TeachingAiMode
{
    /// <summary>An in-process stand-in with the same shapes (development and tests).</summary>
    Mock,

    /// <summary>The teaching endpoints of the AI service over HTTP.</summary>
    Http,
}

/// <summary>How the backend reaches the teaching AI, in the "TeachingAi" section.</summary>
public sealed class TeachingAiOptions
{
    public const string SectionName = "TeachingAi";

    public TeachingAiMode Mode { get; init; } = TeachingAiMode.Mock;

    /// <summary>The AI service, for example https://junior-hub-ai-rose.vercel.app (the same service as the assistant).</summary>
    public string? BaseUrl { get; init; }

    /// <summary>RSA private key (PEM) of its own, audience teaching-ai. Never committed: TeachingAi__SigningKeyPem.</summary>
    public string? SigningKeyPem { get; init; }

    public string Issuer { get; init; } = "JuniorHub.Api";
    public string Audience { get; init; } = "teaching-ai";

    /// <summary>Parsing a whole passage can take a while.</summary>
    [Range(1, 180)] public int TimeoutSeconds { get; init; } = 45;
}

/// <summary>A fresh 5-minute RS256 token, audience teaching-ai, for every call.</summary>
internal sealed class TeachingTokenSigner(IOptions<TeachingAiOptions> options) : IDisposable
{
    private readonly ServiceTokenSigner _signer = new(
        options.Value.SigningKeyPem, options.Value.Issuer, options.Value.Audience, TeachingAiOptions.SectionName);

    public string Create(DateTime nowUtc) => _signer.Create(nowUtc);

    public void Dispose() => _signer.Dispose();
}
