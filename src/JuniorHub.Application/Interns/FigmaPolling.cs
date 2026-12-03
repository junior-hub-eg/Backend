using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Interns;

/*
 * 3 Dec 2026: Figma webhooks need a paid Figma plan, so the server reads each running squad's Figma file through the
 * Figma REST API on a schedule (Figma__AccessToken). What it finds goes through the same recorder as a webhook delivery,
 * with the same ids ("version:{id}", "comment:{id}"), so nothing is counted twice if webhooks are turned on later.
 */

/// <param name="Label">The name the designer gave the version; null for Figma's own autosaves.</param>
public sealed record FigmaVersionInfo(string Id, string? Label, string? Description, string? Handle, DateTime CreatedUtc);

public sealed record FigmaCommentInfo(string Id, string Message, string? Handle, DateTime CreatedUtc);

/// <summary>Figma's REST API with the platform's personal access token.</summary>
public interface IFigmaApi
{
    /// <summary>False until the server has a Figma access token.</summary>
    bool IsConfigured { get; }

    /// <summary>The file's recent versions, newest first; null when Figma could not be read.</summary>
    Task<IReadOnlyList<FigmaVersionInfo>?> GetVersionsAsync(string fileKey, CancellationToken cancellationToken);

    /// <summary>The file's comments; null when Figma could not be read.</summary>
    Task<IReadOnlyList<FigmaCommentInfo>?> GetCommentsAsync(string fileKey, CancellationToken cancellationToken);
}

/// <summary>
/// Reads the Figma file of every squad whose project is not finished and records its named versions (with XP for the
/// file holder) and its comments. A file Figma refuses is skipped until the next run.
/// </summary>
public sealed class FigmaPollJob(IWorkActivityRepository activities, IFigmaApi figma, RecordWorkActivityHandler recorder)
{
    public async Task<(int Files, int Recorded)> RunAsync(CancellationToken cancellationToken)
    {
        if (!figma.IsConfigured) return (0, 0);
        var keys = (await activities.ActiveFigmaUrlsAsync(cancellationToken))
            .Select(url => FigmaFile.TryParseKey(url, out var key) ? key : null)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var recorded = 0;
        foreach (var key in keys)
        {
            var url = $"https://www.figma.com/design/{key}";
            var events = new List<WorkEvent>();
            if (await figma.GetVersionsAsync(key, cancellationToken) is { } versions)
                events.AddRange(versions
                    .Where(v => !string.IsNullOrWhiteSpace(v.Label))
                    .Select(v => new WorkEvent(WorkActivityKind.FigmaVersion, $"version:{v.Id}", v.Label!.Trim(), url, v.Handle, v.CreatedUtc)));
            if (await figma.GetCommentsAsync(key, cancellationToken) is { } comments)
                events.AddRange(comments
                    .Where(c => !string.IsNullOrWhiteSpace(c.Message))
                    .Select(c => new WorkEvent(WorkActivityKind.FigmaComment, $"comment:{c.Id}", c.Message.Trim(), url, c.Handle, c.CreatedUtc)));
            if (events.Count > 0) recorded += await recorder.FigmaAsync(key, events, cancellationToken);
        }
        return (keys.Count, recorded);
    }
}
