using System.Globalization;
using System.Text.Json;
using JuniorHub.Application.Interns;
using JuniorHub.Domain.Enums;
using JuniorHub.Infrastructure.Interns;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// GitHub and Figma call these when something happens on a squad's repository or design file (phase C, 2 Dec 2026). No
/// sign-in: GitHub signs each delivery with the webhook secret, Figma sends the webhook's passcode. A server without
/// them answers 503 to every delivery.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/v1/webhooks")]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class WebhooksController(RecordWorkActivityHandler recorder, TimeProvider clock, ILogger<WebhooksController> logger) : ControllerBase
{
    private const long MaxBody = 5 * 1024 * 1024;

    /// <summary>The organisation's webhook: push and pull_request events (ping answers OK).</summary>
    [HttpPost("github")]
    [RequestSizeLimit(MaxBody)]
    public async Task<IActionResult> GitHub([FromServices] IOptions<GitHubOptions> options, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.WebhookSecret)) return StatusCode(StatusCodes.Status503ServiceUnavailable);
        var body = await ReadBodyAsync(cancellationToken);
        if (!WebhookSignature.IsValidGitHub(options.Value.WebhookSecret, body, Request.Headers["X-Hub-Signature-256"].FirstOrDefault()))
            return Unauthorized();

        var @event = Request.Headers["X-GitHub-Event"].FirstOrDefault() ?? "";
        if (@event is not ("push" or "pull_request")) return Ok(new { received = @event });

        JsonElement root;
        try
        {
            root = JsonDocument.Parse(body).RootElement;
        }
        catch (JsonException)
        {
            return BadRequest();
        }

        var fullName = Text(root, "repository", "full_name") ?? "";
        var slash = fullName.IndexOf('/');
        if (slash <= 0) return Ok(new { recorded = 0 });
        var (owner, repo) = (fullName[..slash], fullName[(slash + 1)..]);

        var events = @event == "push" ? PushEvents(root) : PullRequestEvents(root);
        var recorded = await recorder.GitHubAsync(owner, repo, events, cancellationToken);
        logger.LogInformation("GitHub {Event} on {Repo}: {Recorded} new activities", @event, fullName, recorded);
        return Ok(new { recorded });
    }

    /// <summary>The team's Figma webhooks: FILE_VERSION_UPDATE and FILE_COMMENT (PING answers OK).</summary>
    [HttpPost("figma")]
    [RequestSizeLimit(MaxBody)]
    public async Task<IActionResult> Figma([FromServices] IOptions<FigmaOptions> options, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.WebhookPasscode)) return StatusCode(StatusCodes.Status503ServiceUnavailable);
        JsonElement root;
        try
        {
            root = JsonDocument.Parse(await ReadBodyAsync(cancellationToken)).RootElement;
        }
        catch (JsonException)
        {
            return BadRequest();
        }
        if (root.ValueKind != JsonValueKind.Object || !WebhookSignature.IsValidPasscode(options.Value.WebhookPasscode, Text(root, "passcode")))
            return Unauthorized();

        var type = Text(root, "event_type") ?? "";
        var fileKey = Text(root, "file_key") ?? "";
        var fileName = Text(root, "file_name") ?? "Figma file";
        var actor = Text(root, "triggered_by", "handle");
        var when = Time(root, "timestamp");
        var url = fileKey.Length > 0 ? $"https://www.figma.com/design/{fileKey}" : null;

        WorkEvent? e = type switch
        {
            "FILE_VERSION_UPDATE" when Text(root, "version_id") is { } version => new WorkEvent(
                WorkActivityKind.FigmaVersion, $"version:{version}",
                Text(root, "label") is { Length: > 0 } label ? label : $"New version of {fileName}", url, actor, when),
            "FILE_COMMENT" when Text(root, "comment_id") is { } comment => new WorkEvent(
                WorkActivityKind.FigmaComment, $"comment:{comment}", CommentText(root) ?? $"Comment on {fileName}", url, actor, when),
            _ => null,
        };
        if (e is null) return Ok(new { received = type });

        var recorded = await recorder.FigmaAsync(fileKey, [e], cancellationToken);
        logger.LogInformation("Figma {Event} on {File}: {Recorded} new activities", type, fileKey, recorded);
        return Ok(new { recorded });
    }

    private List<WorkEvent> PushEvents(JsonElement root)
    {
        var pusher = Text(root, "pusher", "name") ?? Text(root, "sender", "login");
        if (!root.TryGetProperty("commits", out var commits) || commits.ValueKind != JsonValueKind.Array) return [];
        return commits.EnumerateArray()
            .Where(c => !(c.TryGetProperty("distinct", out var d) && d.ValueKind == JsonValueKind.False))
            .Select(c => (Sha: Text(c, "id") ?? "", Commit: c))
            .Where(c => c.Sha.Length > 0)
            .Select(c => new WorkEvent(
                WorkActivityKind.Commit, c.Sha, FirstLine(Text(c.Commit, "message")) ?? $"Commit {c.Sha[..Math.Min(7, c.Sha.Length)]}",
                Text(c.Commit, "url"), Text(c.Commit, "author", "username") ?? pusher, Time(c.Commit, "timestamp")))
            .ToList();
    }

    private List<WorkEvent> PullRequestEvents(JsonElement root)
    {
        if (!root.TryGetProperty("pull_request", out var pr) || pr.ValueKind != JsonValueKind.Object) return [];
        var action = Text(root, "action");
        var merged = pr.TryGetProperty("merged", out var m) && m.ValueKind == JsonValueKind.True;
        var number = pr.TryGetProperty("number", out var n) && n.TryGetInt32(out var value) ? value : 0;
        if (number == 0) return [];
        var title = Text(pr, "title") ?? $"Pull request #{number}";
        var author = Text(pr, "user", "login") ?? Text(root, "sender", "login");
        return action switch
        {
            "opened" => [new WorkEvent(WorkActivityKind.PullRequestOpened, $"pr:{number}:opened", title, Text(pr, "html_url"), author, Time(pr, "created_at"))],
            "closed" when merged => [new WorkEvent(WorkActivityKind.PullRequestMerged, $"pr:{number}:merged", title, Text(pr, "html_url"), author, Time(pr, "merged_at"))],
            _ => [],
        };
    }

    private async Task<byte[]> ReadBodyAsync(CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }

    private static string? Text(JsonElement element, params string[] path)
    {
        foreach (var name in path)
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out element)) return null;
        }
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.GetRawText(),
            _ => null,
        };
    }

    private DateTime Time(JsonElement element, string name) =>
        Text(element, name) is { } text && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at)
            ? at.UtcDateTime
            : clock.GetUtcNow().UtcDateTime;

    private static string? FirstLine(string? message) =>
        message?.Split('\n', 2)[0].Trim() is { Length: > 0 } line ? line : null;

    private static string? CommentText(JsonElement root) =>
        root.TryGetProperty("comment", out var parts) && parts.ValueKind == JsonValueKind.Array
            ? string.Concat(parts.EnumerateArray().Select(p => Text(p, "text") ?? "")).Trim() is { Length: > 0 } text ? text : null
            : null;
}
