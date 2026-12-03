using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using JuniorHub.Application.Interns;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JuniorHub.Infrastructure.Interns;

/// <summary>
/// Figma's REST API (https://api.figma.com) with the platform's personal access token (Figma__AccessToken). Reading a
/// file's versions and comments works on every Figma plan; webhooks do not.
/// </summary>
public sealed class FigmaApiClient(HttpClient http, IOptions<FigmaOptions> options, ILogger<FigmaApiClient> logger) : IFigmaApi
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(options.Value.AccessToken);

    public async Task<IReadOnlyList<FigmaVersionInfo>?> GetVersionsAsync(string fileKey, CancellationToken cancellationToken)
    {
        var root = await GetAsync($"v1/files/{Uri.EscapeDataString(fileKey)}/versions", cancellationToken);
        if (root is not { } r || !r.TryGetProperty("versions", out var list) || list.ValueKind != JsonValueKind.Array) return null;
        return list.EnumerateArray()
            .Select(v => (Id: Text(v, "id"), v))
            .Where(x => x.Id is { Length: > 0 })
            .Select(x => new FigmaVersionInfo(x.Id!, Text(x.v, "label"), Text(x.v, "description"), Text(x.v, "user", "handle"), Time(x.v, "created_at")))
            .ToList();
    }

    public async Task<IReadOnlyList<FigmaCommentInfo>?> GetCommentsAsync(string fileKey, CancellationToken cancellationToken)
    {
        var root = await GetAsync($"v1/files/{Uri.EscapeDataString(fileKey)}/comments", cancellationToken);
        if (root is not { } r || !r.TryGetProperty("comments", out var list) || list.ValueKind != JsonValueKind.Array) return null;
        return list.EnumerateArray()
            .Select(c => (Id: Text(c, "id"), c))
            .Where(x => x.Id is { Length: > 0 })
            .Select(x => new FigmaCommentInfo(x.Id!, Text(x.c, "message") ?? "", Text(x.c, "user", "handle"), Time(x.c, "created_at")))
            .ToList();
    }

    private async Task<JsonElement?> GetAsync(string path, CancellationToken cancellationToken)
    {
        if (!IsConfigured) return null;
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri("https://api.figma.com/"), path));
        request.Headers.Add("X-Figma-Token", options.Value.AccessToken);
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Figma answered {Status} for {Path}.", (int)response.StatusCode, path);
                return null;
            }
            return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            if (cancellationToken.IsCancellationRequested) throw;
            logger.LogWarning(exception, "Could not read {Path} from Figma.", path);
            return null;
        }
    }

    private static string? Text(JsonElement element, params string[] path)
    {
        foreach (var name in path)
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out element)) return null;
        return element.ValueKind == JsonValueKind.String ? element.GetString() : null;
    }

    private static DateTime Time(JsonElement element, string name) =>
        Text(element, name) is { } text && DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var when)
            ? when
            : DateTime.UtcNow;
}
