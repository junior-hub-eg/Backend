using System.ComponentModel.DataAnnotations;

namespace JuniorHub.Infrastructure.DiscoveryAi;

public enum DiscoveryAiMode
{
    /// <summary>An in-process stand-in with the same contract, until the real service is ready.</summary>
    Mock,

    /// <summary>The real Discovery AI service over HTTP (docs/discovery-ai-contract.md).</summary>
    Http,
}

/// <summary>How the backend reaches the Discovery AI service, in the "DiscoveryAi" section.</summary>
public sealed class DiscoveryAiOptions
{
    public const string SectionName = "DiscoveryAi";

    public DiscoveryAiMode Mode { get; init; } = DiscoveryAiMode.Mock;

    /// <summary>For example https://discovery-ai.example.com (Http mode).</summary>
    public string? BaseUrl { get; init; }

    /// <summary>
    /// RSA private key (PEM) that signs the service token (RS256, JH-SRS §6.3). The AI service holds the public key.
    /// Never committed: set DiscoveryAi__SigningKeyPem on the server.
    /// </summary>
    public string? SigningKeyPem { get; init; }

    public string Issuer { get; init; } = "JuniorHub.Api";
    public string Audience { get; init; } = "discovery-ai";

    /// <summary>JH-SRS §3.2: 20 s per turn, 30 s for the result, no automatic retry.</summary>
    [Range(1, 120)] public int TurnTimeoutSeconds { get; init; } = 20;
    [Range(1, 120)] public int ResultTimeoutSeconds { get; init; } = 30;
}
