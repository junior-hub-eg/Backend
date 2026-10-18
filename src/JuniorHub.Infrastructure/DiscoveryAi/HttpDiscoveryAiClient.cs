using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using JuniorHub.Application.Discovery;
using JuniorHub.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JuniorHub.Infrastructure.DiscoveryAi;

/// <summary>
/// The real Discovery AI service (JH-SRS §6, docs/discovery-ai-contract.md). Snake_case JSON, a fresh service token per
/// call, per-call timeouts and no retry. Audio travels in memory only; bodies are never logged (BR-05, NFR-13).
/// </summary>
internal sealed class HttpDiscoveryAiClient(
    HttpClient http,
    ServiceTokenSigner tokens,
    IOptions<DiscoveryAiOptions> options,
    TimeProvider clock,
    ILogger<HttpDiscoveryAiClient> logger) : IDiscoveryAiClient
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>
    /// The AI service requires a grade, and students who registered alone have none: they are sent as Grade 9,
    /// the grade the questions are written for.
    /// </summary>
    internal const int DefaultGrade = 9;

    public async Task<AiCallResult<AiTurn>> TurnAsync(AiTurnRequest request, CancellationToken cancellationToken)
    {
        var body = new TurnWire(
            request.InterviewId, request.StudentRef, request.Grade ?? DefaultGrade, Tracks(request.Tracks), Exchanges(request.History),
            request.Answer is { } a
                ? new AnswerWire(a.OrderIndex, a.QuestionText,
                    a.Audio is null ? null : Convert.ToBase64String(a.Audio), a.Audio is null ? null : a.AudioMimeType, a.Transcript)
                : null,
            request.MaxQuestions, request.Speak, request.Path, request.ChosenTrackCode);

        var response = await PostAsync<TurnResponseWire>("v1/discovery/turns", body, options.Value.TurnTimeoutSeconds, cancellationToken);
        if (response.Value is not { } turn) return AiCallResult<AiTurn>.Failed(response.FailureReason!);

        Log("turn", turn.Meta);
        return AiCallResult<AiTurn>.Ok(new AiTurn(
            turn.Answered?.Transcript,
            turn.NextQuestion is { QuestionText: { Length: > 0 } text } q ? new AiQuestion(q.OrderIndex, text, q.AudioBase64, q.AudioMimeType) : null,
            turn.Finished, turn.Meta?.PromptVersion, turn.Meta?.ModelId));
    }

    public async Task<AiCallResult<AiResult>> ResultAsync(AiResultRequest request, CancellationToken cancellationToken)
    {
        var body = new ResultWire(request.InterviewId, request.StudentRef, request.Grade ?? DefaultGrade, Tracks(request.Tracks), Exchanges(request.Responses),
            request.Path, request.ChosenTrackCode);

        var response = await PostAsync<ResultResponseWire>("v1/discovery/results", body, options.Value.ResultTimeoutSeconds, cancellationToken);
        if (response.Value is not { } result) return AiCallResult<AiResult>.Failed(response.FailureReason!);
        if (result.Recommendations is null || result.Recommendations.Any(r => r.TrackCode is null))
            return AiCallResult<AiResult>.Failed("result missing fields");

        Log("result", result.Meta);
        return AiCallResult<AiResult>.Ok(new AiResult(
            result.Recommendations
                .Select(r => new AiRecommendation(r.Rank, r.TrackCode!, r.MatchPercent, r.Reason ?? "", r.Level ?? TrackLevel.Beginner, r.LevelReason ?? ""))
                .ToList(),
            result.Summary ?? "", result.Meta?.PromptVersion, result.Meta?.ModelId));
    }

    private async Task<AiCallResult<T>> PostAsync<T>(string path, object body, int timeoutSeconds, CancellationToken cancellationToken)
        where T : class
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body, options: Json) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.Create(clock.GetUtcNow().UtcDateTime));
        request.Headers.Add("X-Request-Id", Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N"));

        try
        {
            using var response = await http.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Discovery AI {Path} answered {Status}", path, (int)response.StatusCode);
                return AiCallResult<T>.Failed($"status {(int)response.StatusCode}");
            }
            var value = await response.Content.ReadFromJsonAsync<T>(Json, timeout.Token);
            return value is null ? AiCallResult<T>.Failed("empty body") : AiCallResult<T>.Ok(value);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Discovery AI {Path} timed out after {Seconds} s", path, timeoutSeconds);
            return AiCallResult<T>.Failed("timeout");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or NotSupportedException)
        {
            logger.LogWarning("Discovery AI {Path} failed: {Error}", path, ex.GetType().Name);
            return AiCallResult<T>.Failed(ex.GetType().Name);
        }
    }

    // NFR-13: prompt version, model and latency only; never audio or transcripts.
    private void Log(string call, MetaWire? meta) =>
        logger.LogInformation("Discovery AI {Call}: prompt {PromptVersion}, model {ModelId}, {LatencyMs} ms",
            call, meta?.PromptVersion, meta?.ModelId, meta?.LatencyMs);

    private static List<TrackWire> Tracks(IReadOnlyList<AiTrack> tracks) => tracks.Select(t => new TrackWire(t.Code, t.Name, t.Profile)).ToList();

    private static List<ExchangeWire> Exchanges(IReadOnlyList<AiExchange> items) =>
        items.Select(e => new ExchangeWire(e.OrderIndex, e.QuestionText, e.Transcript)).ToList();

    // Wire shapes of docs/discovery-ai-contract.md. Names become snake_case.
    internal sealed record TrackWire(string Code, string Name, string Profile);
    internal sealed record ExchangeWire(int OrderIndex, string QuestionText, string Transcript);
    internal sealed record AnswerWire(int OrderIndex, string QuestionText, string? AudioBase64, string? AudioMimeType, string? Transcript);
    internal sealed record TurnWire(Guid InterviewId, Guid StudentRef, int? Grade, List<TrackWire> Tracks, List<ExchangeWire> History,
        AnswerWire? Answer, int MaxQuestions, bool Speak, DiscoveryPath Path, string? ChosenTrackCode);
    internal sealed record ResultWire(Guid InterviewId, Guid StudentRef, int? Grade, List<TrackWire> Tracks, List<ExchangeWire> Responses,
        DiscoveryPath Path, string? ChosenTrackCode);

    internal sealed record MetaWire(string? PromptVersion, string? ModelId, int? LatencyMs);
    internal sealed record AnsweredWire(int OrderIndex, string? Transcript);
    internal sealed record QuestionWire(int OrderIndex, string? QuestionText, string? AudioBase64, string? AudioMimeType);
    internal sealed record TurnResponseWire(AnsweredWire? Answered, QuestionWire? NextQuestion, bool Finished, MetaWire? Meta);
    internal sealed record RecommendationWire(int Rank, string? TrackCode, int MatchPercent, string? Reason, TrackLevel? Level, string? LevelReason);
    internal sealed record ResultResponseWire(List<RecommendationWire>? Recommendations, string? Summary, MetaWire? Meta);
}
