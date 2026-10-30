using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using JuniorHub.Application.Discovery;
using JuniorHub.Application.TeachingAi;
using JuniorHub.Infrastructure.DiscoveryAi;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JuniorHub.Infrastructure.TeachingAi;

/// <summary>The teaching endpoints of the AI service: snake_case JSON, a fresh token per call, one timeout, no retry.</summary>
internal sealed class HttpTeachingAiClient(
    HttpClient http, TeachingTokenSigner tokens, IOptions<TeachingAiOptions> options, TimeProvider clock, ILogger<HttpTeachingAiClient> logger)
    : ITeachingAiClient
{
    private static JsonSerializerOptions Json => HttpDiscoveryAiClient.Json;

    public async Task<AiCallResult<VideoLinkIdeas>> VideoLinksAsync(string trackName, string videoTitle, string subject, int? grade, CancellationToken cancellationToken) =>
        await PostAsync<VideoLinkIdeas>("v1/teaching/video-links",
            new { TrackName = trackName, VideoTitle = videoTitle, Subject = subject, Grade = grade, Language = "ar" }, cancellationToken);

    public async Task<AiCallResult<IReadOnlyList<QuizQuestion>>> QuickCheckAsync(string title, string context, int count, CancellationToken cancellationToken)
    {
        var result = await PostAsync<QuestionsWire>("v1/teaching/quick-check", new { Title = title, Context = context, Count = count, Language = "ar" }, cancellationToken);
        return result.Succeeded ? AiCallResult<IReadOnlyList<QuizQuestion>>.Ok(result.Value!.Questions) : AiCallResult<IReadOnlyList<QuizQuestion>>.Failed(result.FailureReason!);
    }

    public async Task<AiCallResult<string>> OcrAsync(string imageBase64, string mimeType, CancellationToken cancellationToken)
    {
        var result = await PostAsync<OcrWire>("v1/teaching/grammar/ocr", new { ImageBase64 = imageBase64, MimeType = mimeType }, cancellationToken);
        return result.Succeeded && !string.IsNullOrWhiteSpace(result.Value!.Text)
            ? AiCallResult<string>.Ok(result.Value.Text!) : AiCallResult<string>.Failed(result.FailureReason ?? "empty text");
    }

    public async Task<AiCallResult<IReadOnlyList<ParsedSentence>>> ParseAsync(string text, CancellationToken cancellationToken)
    {
        var result = await PostAsync<SentencesWire>("v1/teaching/grammar/parse", new { Text = text }, cancellationToken);
        return result.Succeeded ? AiCallResult<IReadOnlyList<ParsedSentence>>.Ok(result.Value!.Sentences) : AiCallResult<IReadOnlyList<ParsedSentence>>.Failed(result.FailureReason!);
    }

    public async Task<AiCallResult<GrammarLesson>> LessonAsync(string topicTitle, IReadOnlyList<string> roles, int difficulty, CancellationToken cancellationToken) =>
        await PostAsync<GrammarLesson>("v1/teaching/grammar/lesson", new { TopicTitle = topicTitle, Roles = roles, Difficulty = difficulty }, cancellationToken);

    public async Task<AiCallResult<GrammarFeedback>> FeedbackAsync(
        string topicTitle, string sentence, IReadOnlyList<GrammarMistake> mistakes, CancellationToken cancellationToken) =>
        await PostAsync<GrammarFeedback>("v1/teaching/grammar/feedback", new { TopicTitle = topicTitle, Sentence = sentence, Mistakes = mistakes }, cancellationToken);

    public async Task<AiCallResult<string>> AskAsync(
        string topicTitle, string question, string context, IReadOnlyList<AskTurn> history, CancellationToken cancellationToken)
    {
        var result = await PostAsync<AnswerWire>("v1/teaching/grammar/ask",
            new { TopicTitle = topicTitle, Question = question, Context = context, History = history }, cancellationToken);
        return result.Succeeded && !string.IsNullOrWhiteSpace(result.Value!.Answer)
            ? AiCallResult<string>.Ok(result.Value.Answer!) : AiCallResult<string>.Failed(result.FailureReason ?? "empty answer");
    }

    public async Task<AiCallResult<VideoSummary>> VideoSummaryAsync(string videoTitle, string transcript, string language, CancellationToken cancellationToken)
    {
        var result = await PostAsync<VideoSummary>("v1/teaching/video-summary",
            new { VideoTitle = videoTitle, Transcript = transcript, Language = language }, cancellationToken);
        return result.Succeeded && new[] { result.Value!.WhatItIs, result.Value.HowItWorks, result.Value.WhereUsed }.All(p => !string.IsNullOrWhiteSpace(p))
            ? result : AiCallResult<VideoSummary>.Failed(result.FailureReason ?? "empty summary");
    }

    public async Task<AiCallResult<IReadOnlyList<string>>> LinkIdeasAsync(
        string videoTitle, IReadOnlyList<string> summary, string subject, int? grade, IReadOnlyList<string> avoid, string language, CancellationToken cancellationToken)
    {
        var result = await PostAsync<IdeasWire>("v1/teaching/link-ideas",
            new { VideoTitle = videoTitle, Summary = summary, Subject = subject, Grade = grade, Avoid = avoid, Language = language }, cancellationToken);
        return result.Succeeded && result.Value!.Ideas.Count > 0
            ? AiCallResult<IReadOnlyList<string>>.Ok(result.Value.Ideas) : AiCallResult<IReadOnlyList<string>>.Failed(result.FailureReason ?? "no ideas");
    }

    public async Task<AiCallResult<IReadOnlyList<QuizQuestion>>> ConceptQuickCheckAsync(
        string videoTitle, IReadOnlyList<string> summary, string subject, string link, int? grade, int count, string language, CancellationToken cancellationToken)
    {
        var result = await PostAsync<QuestionsWire>("v1/teaching/concept-quick-check",
            new { VideoTitle = videoTitle, Summary = summary, Subject = subject, Link = link, Grade = grade, Count = count, Language = language }, cancellationToken);
        return result.Succeeded ? AiCallResult<IReadOnlyList<QuizQuestion>>.Ok(result.Value!.Questions) : AiCallResult<IReadOnlyList<QuizQuestion>>.Failed(result.FailureReason!);
    }

    private async Task<AiCallResult<T>> PostAsync<T>(string path, object body, CancellationToken cancellationToken) where T : class
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.Value.TimeoutSeconds));
        using var message = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body, options: Json) };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.Create(clock.GetUtcNow().UtcDateTime));
        message.Headers.Add("X-Request-Id", Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N"));
        try
        {
            using var response = await http.SendAsync(message, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Teaching AI {Path} answered {Status}", path, (int)response.StatusCode);
                return AiCallResult<T>.Failed($"status {(int)response.StatusCode}");
            }
            var value = await response.Content.ReadFromJsonAsync<T>(Json, timeout.Token);
            return value is null ? AiCallResult<T>.Failed("empty") : AiCallResult<T>.Ok(value);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Teaching AI {Path} timed out", path);
            return AiCallResult<T>.Failed("timeout");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or NotSupportedException)
        {
            logger.LogWarning("Teaching AI {Path} failed: {Error}", path, ex.GetType().Name);
            return AiCallResult<T>.Failed(ex.GetType().Name);
        }
    }

    private sealed record QuestionsWire(List<QuizQuestion> Questions);
    private sealed record IdeasWire(List<string> Ideas);
    private sealed record OcrWire(string? Text);
    private sealed record AnswerWire(string? Answer);
    private sealed record SentencesWire(List<ParsedSentence> Sentences);
}
