using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Discovery;

/// <summary>
/// Path: KnowsTrack (send TrackCode), Unsure (default) or Exploring, from the intro screen.
/// Ignored when an interview in progress is resumed.
/// </summary>
public sealed record StartInterviewRequest(bool StartAgain = false, DiscoveryPath Path = DiscoveryPath.Unsure, string? TrackCode = null);

/// <summary>A question to show and play. Audio is passed through from the AI service and never stored.</summary>
public sealed record QuestionDto(int OrderIndex, string Text, string? AudioBase64, string? AudioMimeType);

/// <summary>JH-SRS §5.3 "Start Track Discovery". <see cref="Resumed"/> is true when an interview in progress was returned.</summary>
public sealed record StartInterviewResponse(
    Guid InterviewId, bool Resumed, int MaxQuestions, int MaxMinutes, int AnsweredCount, bool CanFinishNow, QuestionDto Question,
    string Path);

/// <summary>An answer: typed text, or audio held in memory only (BR-05).</summary>
public sealed record SubmitAnswerInput(int OrderIndex, string? Text, byte[]? Audio, string? AudioMimeType);

public sealed record AnsweredDto(int OrderIndex, string Transcript);

/// <summary>
/// JH-SRS §5.3 "Submit an answer". <see cref="RetryAsText"/>: the voice answer could not be processed; ask the student
/// to type the same answer (FR-DISC-06). <see cref="Finished"/>: no more questions; call finish.
/// </summary>
public sealed record SubmitAnswerResponse(
    AnsweredDto? Answered, QuestionDto? NextQuestion, bool Finished, bool CanFinishNow, bool RetryAsText);

public sealed record RecommendationDto(
    int Rank, string TrackCode, string TrackName, int MatchPercent, string Reason, string Level, string LevelReason);

/// <summary>JH-SRS §5.3 "Finish and get the top 3", with the level per track (16 Oct 2026).</summary>
public sealed record DiscoveryResultResponse(Guid InterviewId, string? Summary, IReadOnlyList<RecommendationDto> Recommendations, DateTime CompletedUtc);

/// <summary>What Courses shows on opening: no interview yet, one to continue, or the latest result (US-11, US-12).</summary>
public sealed record CurrentDiscoveryResponse(string Status, StartInterviewResponse? InProgress, DiscoveryResultResponse? Result);

public static class DiscoveryErrors
{
    public static readonly Error NotFound = new("DISCOVERY_NOT_FOUND", "We could not find this interview.", ErrorType.NotFound);
    public static readonly Error NotInProgress = new("INTERVIEW_NOT_IN_PROGRESS", "This interview has already ended.", ErrorType.Conflict);
    public static readonly Error WrongQuestion = new("WRONG_QUESTION", "This answer is for a different question. Please refresh.", ErrorType.Conflict);
    public static readonly Error UnknownTrack = Error.Validation(new Dictionary<string, string[]>
    {
        ["trackCode"] = ["Choose the track you want, or pick another way to start."],
    });

    public static readonly Error NotEnoughAnswers = new("NOT_ENOUGH_ANSWERS", "Answer at least 5 questions to see your result.", ErrorType.Conflict);
}
