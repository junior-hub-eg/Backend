using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Discovery;

/// <summary>
/// The Discovery AI service (JH-SRS §6, docs/discovery-ai-contract.md). Stateless: every call carries what it needs.
/// Failures and timeouts come back as a failed result, never as an exception, so the interview can fall back.
/// </summary>
public interface IDiscoveryAiClient
{
    Task<AiCallResult<AiTurn>> TurnAsync(AiTurnRequest request, CancellationToken cancellationToken);

    Task<AiCallResult<AiResult>> ResultAsync(AiResultRequest request, CancellationToken cancellationToken);
}

public sealed record AiCallResult<T>(T? Value, string? FailureReason)
{
    public bool Succeeded => Value is not null;

    public static AiCallResult<T> Ok(T value) => new(value, null);
    public static AiCallResult<T> Failed(string reason) => new(default, reason);
}

/// <summary>A track as the AI service sees it: no ids, only the code, name and discovery profile.</summary>
public sealed record AiTrack(string Code, string Name, string Profile);

public sealed record AiExchange(int OrderIndex, string QuestionText, string Transcript);

/// <summary>The student's answer to the current question: audio (kept in memory only, BR-05) or typed text.</summary>
public sealed record AiAnswer(int OrderIndex, string QuestionText, byte[]? Audio, string? AudioMimeType, string? Transcript);

/// <summary>
/// One turn. <see cref="Answer"/> is null on the first call. The student is only <see cref="StudentRef"/>:
/// no name, email or school ever reaches the AI service (BR-15).
/// </summary>
public sealed record AiTurnRequest(
    Guid InterviewId, Guid StudentRef, int? Grade, IReadOnlyList<AiTrack> Tracks, IReadOnlyList<AiExchange> History,
    AiAnswer? Answer, int MaxQuestions, bool Speak);

public sealed record AiQuestion(int OrderIndex, string Text, string? AudioBase64, string? AudioMimeType);

public sealed record AiTurn(string? AnsweredTranscript, AiQuestion? NextQuestion, bool Finished, string? PromptVersion, string? ModelId);

public sealed record AiResultRequest(
    Guid InterviewId, Guid StudentRef, int? Grade, IReadOnlyList<AiTrack> Tracks, IReadOnlyList<AiExchange> Responses);

public sealed record AiRecommendation(int Rank, string TrackCode, int MatchPercent, string Reason, TrackLevel Level, string LevelReason);

public sealed record AiResult(IReadOnlyList<AiRecommendation> Recommendations, string Summary, string? PromptVersion, string? ModelId);
