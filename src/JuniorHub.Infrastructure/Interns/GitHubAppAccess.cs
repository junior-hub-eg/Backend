using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using JuniorHub.Application.Interns;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JuniorHub.Infrastructure.Interns;

/// <summary>
/// The Junior Hub GitHub App, installed on the Junior Hub organisation with the "Administration: read and write"
/// repository permission. Secrets live only in the server's settings (GitHub__AppId, GitHub__InstallationId,
/// GitHub__PrivateKey with the App's PEM key); without them every invite waits as "not connected".
/// </summary>
public sealed class GitHubOptions
{
    public const string SectionName = "GitHub";

    public string? AppId { get; set; }
    public string? InstallationId { get; set; }

    /// <summary>The App's private key (PEM). "\n" written as two characters is accepted.</summary>
    public string? PrivateKey { get; set; }

    /// <summary>The secret of the organisation's webhook (GitHub__WebhookSecret): every delivery is signed with it.</summary>
    public string? WebhookSecret { get; set; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(AppId) && !string.IsNullOrWhiteSpace(InstallationId) && !string.IsNullOrWhiteSpace(PrivateKey);
}

/// <summary>
/// The Figma webhooks of the Junior Hub team (Figma__WebhookPasscode): Figma sends the passcode chosen when the webhook was
/// created in every delivery. Webhooks need a paid Figma plan; on the free plan the server reads the files instead with a
/// personal access token (Figma__AccessToken, "File content" and "Comments" read scopes) every PollMinutes.
/// </summary>
public sealed class FigmaOptions
{
    public const string SectionName = "Figma";

    public string? WebhookPasscode { get; set; }

    public string? AccessToken { get; set; }

    /// <summary>How often the files are read; at least 5 minutes, 15 by default.</summary>
    public int PollMinutes { get; set; } = 15;
}

/// <summary>Checks that a webhook delivery really comes from GitHub or Figma.</summary>
public static class WebhookSignature
{
    /// <summary>X-Hub-Signature-256: "sha256=" and the HMAC-SHA256 of the raw body with the webhook secret.</summary>
    public static bool IsValidGitHub(string secret, byte[] body, string? header)
    {
        if (header is null || !header.StartsWith("sha256=", StringComparison.Ordinal)) return false;
        byte[] given;
        try
        {
            given = Convert.FromHexString(header["sha256=".Length..]);
        }
        catch (FormatException)
        {
            return false;
        }
        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body);
        return CryptographicOperations.FixedTimeEquals(expected, given);
    }

    public static bool IsValidPasscode(string expected, string? given) =>
        given is not null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(given));
}

/// <summary>
/// Adds a collaborator through the GitHub REST API (PUT /repos/{owner}/{repo}/collaborators/{username}): 201 is a new
/// invite, 204 an existing collaborator whose permission is now the one asked for.
/// </summary>
internal sealed class GitHubAppAccess(HttpClient http, IOptions<GitHubOptions> options, TimeProvider clock, ILogger<GitHubAppAccess> logger)
    : IGitHubAccess
{
    private static readonly SemaphoreSlim TokenLock = new(1, 1);
    private static (string Token, DateTimeOffset ExpiresUtc)? _token;

    public async Task<RepoAccessResult> GrantAsync(string owner, string repo, string username, RepoPermission permission, CancellationToken cancellationToken)
    {
        try
        {
            return await SendAsync(owner, repo, username, permission, cancellationToken);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or CryptographicException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(e, "GitHub collaborator invite for {Owner}/{Repo} failed", owner, repo);
            return new(RepoAccessOutcome.Failed, e is CryptographicException
                ? "The Junior Hub App's private key could not be read. Check the App settings."
                : "GitHub did not answer. Try again later.");
        }
    }

    private async Task<RepoAccessResult> SendAsync(string owner, string repo, string username, RepoPermission permission, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.IsConfigured) return new(RepoAccessOutcome.NotConfigured);

        var token = await InstallationTokenAsync(settings, cancellationToken);
        if (token is null) return new(RepoAccessOutcome.Failed, "GitHub refused the Junior Hub App's key. Check the App settings.");

        using var request = new HttpRequestMessage(HttpMethod.Put,
            $"https://api.github.com/repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(repo)}/collaborators/{Uri.EscapeDataString(username)}")
        {
            Content = JsonContent.Create(new { permission = permission == RepoPermission.Read ? "pull" : "push" }),
        };
        Authorize(request, "token", token);
        using var response = await http.SendAsync(request, cancellationToken);

        switch (response.StatusCode)
        {
            case HttpStatusCode.Created: return new(RepoAccessOutcome.Invited);
            case HttpStatusCode.NoContent: return new(RepoAccessOutcome.Granted);
            case HttpStatusCode.NotFound: return new(RepoAccessOutcome.Failed, "The repository was not found, or the App is not installed on it.");
            case HttpStatusCode.UnprocessableEntity: return new(RepoAccessOutcome.Failed, $"GitHub has no user @{username}, or cannot invite them.");
            case HttpStatusCode.Forbidden: return new(RepoAccessOutcome.Failed, "The Junior Hub App may not manage this repository's collaborators.");
            default:
                logger.LogWarning("GitHub collaborator invite for {Owner}/{Repo} answered {Status}", owner, repo, (int)response.StatusCode);
                return new(RepoAccessOutcome.Failed, $"GitHub answered {(int)response.StatusCode}. Try again later.");
        }
    }

    private async Task<string?> InstallationTokenAsync(GitHubOptions settings, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        if (_token is { } cached && cached.ExpiresUtc > now.AddMinutes(5)) return cached.Token;

        await TokenLock.WaitAsync(cancellationToken);
        try
        {
            if (_token is { } again && again.ExpiresUtc > now.AddMinutes(5)) return again.Token;
            using var request = new HttpRequestMessage(HttpMethod.Post, $"https://api.github.com/app/installations/{settings.InstallationId}/access_tokens");
            Authorize(request, "Bearer", AppJwt(settings, now));
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("GitHub App installation token failed with {Status}", (int)response.StatusCode);
                return null;
            }
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var token = body.RootElement.GetProperty("token").GetString()!;
            var expires = body.RootElement.TryGetProperty("expires_at", out var e) && e.TryGetDateTimeOffset(out var at) ? at : now.AddMinutes(50);
            _token = (token, expires);
            return token;
        }
        finally
        {
            TokenLock.Release();
        }
    }

    private static void Authorize(HttpRequestMessage request, string scheme, string value)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue(scheme, value);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("JuniorHub", "1.0"));
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
    }

    /// <summary>The App's own token: an RS256 JWT, issued a minute in the past (clock drift) and valid for nine minutes.</summary>
    internal static string AppJwt(GitHubOptions settings, DateTimeOffset now)
    {
        static string B64(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var header = B64(JsonSerializer.SerializeToUtf8Bytes(new { alg = "RS256", typ = "JWT" }));
        var payload = B64(JsonSerializer.SerializeToUtf8Bytes(new
        {
            iat = now.AddSeconds(-60).ToUnixTimeSeconds(),
            exp = now.AddMinutes(9).ToUnixTimeSeconds(),
            iss = settings.AppId,
        }));
        using var rsa = RSA.Create();
        rsa.ImportFromPem(settings.PrivateKey!.Replace("\\n", "\n"));
        var signature = rsa.SignData(Encoding.ASCII.GetBytes($"{header}.{payload}"), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return $"{header}.{payload}.{B64(signature)}";
    }
}
