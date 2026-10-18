using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Discovery;

/// <summary>
/// One Track Discovery interview. The backend owns it; the AI service keeps nothing.
/// Questions, answers and the top 3 are changed only through this class.
/// </summary>
public sealed class DiscoveryInterview : Entity
{
    private readonly List<DiscoveryAnswer> _answers = [];
    private readonly List<DiscoveryRecommendation> _recommendations = [];

    private DiscoveryInterview() { }

    public const string ExploringLevelReason = "You are exploring, so you will start from the first steps.";

    public DiscoveryInterview(
        Guid studentId, DateTime startedUtc, int maxQuestions = BusinessRules.DiscoveryMaxQuestions,
        DiscoveryPath path = DiscoveryPath.Unsure, Guid? chosenTrackId = null)
    {
        if (maxQuestions is < 1 or > BusinessRules.DiscoveryMaxQuestions)
            throw new ArgumentOutOfRangeException(nameof(maxQuestions), $"At most {BusinessRules.DiscoveryMaxQuestions} questions (BR-04).");
        if ((path == DiscoveryPath.KnowsTrack) != chosenTrackId.HasValue)
            throw new ArgumentException("A chosen track is given exactly when the student knows the track they want.", nameof(chosenTrackId));

        StudentId = studentId;
        Path = path;
        ChosenTrackId = chosenTrackId;
        Status = InterviewStatus.InProgress;
        Mode = InterviewMode.Voice;
        MaxQuestions = maxQuestions;
        StartedUtc = startedUtc;
    }

    public Guid StudentId { get; private set; }
    public InterviewStatus Status { get; private set; }
    public DiscoveryPath Path { get; private set; }

    /// <summary>The track the student said they want (KnowsTrack path only).</summary>
    public Guid? ChosenTrackId { get; private set; }

    /// <summary>Voice by default (BR-04); becomes Text or Mixed as answers arrive.</summary>
    public InterviewMode Mode { get; private set; }
    public int MaxQuestions { get; private set; }
    public ResultSource? ResultSource { get; private set; }
    public string? AiSummary { get; private set; }
    public string? PromptVersion { get; private set; }
    public string? ModelId { get; private set; }
    public DateTime StartedUtc { get; private set; }
    public DateTime? CompletedUtc { get; private set; }

    public IReadOnlyList<DiscoveryAnswer> Answers => _answers;
    public IReadOnlyList<DiscoveryRecommendation> Recommendations => _recommendations;

    public int AnsweredCount => _answers.Count(a => a.IsAnswered);

    /// <summary>The latest question asked. By order index, because rows loaded from the database have no guaranteed order.</summary>
    public DiscoveryAnswer? Current => _answers.MaxBy(a => a.OrderIndex);
    public bool AllQuestionsAnswered => AnsweredCount >= MaxQuestions;
    public bool CanFinishEarly => AnsweredCount >= BusinessRules.DiscoveryMinAnswersToFinishEarly;
    public bool IsTimeUp(DateTime nowUtc, TimeSpan maxDuration) => nowUtc - StartedUtc >= maxDuration;

    /// <summary>Adds the next question. The previous one must be answered first.</summary>
    public DiscoveryAnswer AskQuestion(string questionText, QuestionSource source, DateTime nowUtc)
    {
        EnsureInProgress();
        if (_answers.Count >= MaxQuestions)
            throw new DomainException("INTERVIEW_FULL", "The interview already has all its questions.");
        if (Current is { IsAnswered: false })
            throw new DomainException("QUESTION_PENDING", "The current question has not been answered yet.");

        var answer = new DiscoveryAnswer(Id, _answers.Count + 1, questionText, source, nowUtc);
        _answers.Add(answer);
        return answer;
    }

    /// <summary>Stores the transcript of the current question. Audio is never passed in (BR-05).</summary>
    public void Answer(int orderIndex, string transcript, AnswerMode mode, DateTime nowUtc)
    {
        EnsureInProgress();
        var current = Current;
        if (current is null || current.OrderIndex != orderIndex || current.IsAnswered)
            throw new DomainException("WRONG_QUESTION", "Only the current question can be answered.");

        var isFirstAnswer = AnsweredCount == 0;
        current.SetAnswer(transcript, mode, nowUtc);
        Mode = isFirstAnswer ? ToInterviewMode(mode) : Mode == ToInterviewMode(mode) ? Mode : InterviewMode.Mixed;
    }

    /// <summary>
    /// Stores the top 3 in rank order and completes the interview (FR-DISC-08). The list must be
    /// exactly 3 distinct tracks with match % from 0 to 100 in descending order.
    /// </summary>
    public void Complete(
        IReadOnlyList<TrackRecommendation> topTracks,
        string? summary,
        ResultSource source,
        string? promptVersion,
        string? modelId,
        DateTime nowUtc)
    {
        EnsureInProgress();
        topTracks = ApplyPathRules(topTracks);

        for (var i = 0; i < topTracks.Count; i++)
        {
            var t = topTracks[i];
            _recommendations.Add(new DiscoveryRecommendation(Id, t.TrackId, i + 1, t.MatchPercent, t.Reason, t.Level, t.LevelReason));
        }

        AiSummary = summary;
        ResultSource = source;
        PromptVersion = promptVersion;
        ModelId = modelId;
        Status = InterviewStatus.Completed;
        CompletedUtc = nowUtc;
    }

    public void Abandon()
    {
        EnsureInProgress();
        Status = InterviewStatus.Abandoned;
    }

    /// <summary>
    /// The general rules (<see cref="ValidateRecommendations"/>) and this interview's path: an exploring student starts
    /// every track at Beginner; a student who knows their track gets it first. Returns the result to store.
    /// </summary>
    public IReadOnlyList<TrackRecommendation> ApplyPathRules(IReadOnlyList<TrackRecommendation> topTracks)
    {
        ValidateRecommendations(topTracks);
        if (Path == DiscoveryPath.KnowsTrack && topTracks[0].TrackId != ChosenTrackId)
            throw new DomainException("INVALID_RESULT", "The track the student chose must come first.");
        return Path == DiscoveryPath.Exploring
            ? topTracks.Select(t => t with { Level = TrackLevel.Beginner, LevelReason = ExploringLevelReason }).ToList()
            : topTracks;
    }

    public static void ValidateRecommendations(IReadOnlyList<TrackRecommendation> topTracks)
    {
        if (topTracks.Count != BusinessRules.DiscoveryRecommendationCount)
            throw new DomainException("INVALID_RESULT", $"Exactly {BusinessRules.DiscoveryRecommendationCount} tracks are required.");
        if (topTracks.Select(t => t.TrackId).Distinct().Count() != topTracks.Count)
            throw new DomainException("INVALID_RESULT", "Recommended tracks must be distinct.");
        if (topTracks.Any(t => t.MatchPercent is < 0 or > 100))
            throw new DomainException("INVALID_RESULT", "Match % must be 0 to 100.");
        if (topTracks.Zip(topTracks.Skip(1)).Any(p => p.First.MatchPercent < p.Second.MatchPercent))
            throw new DomainException("INVALID_RESULT", "Match % must be in descending order.");
        if (topTracks.Any(t => string.IsNullOrWhiteSpace(t.Reason)))
            throw new DomainException("INVALID_RESULT", "Every recommendation needs a reason.");
        if (topTracks.Any(t => !Enum.IsDefined(t.Level) || string.IsNullOrWhiteSpace(t.LevelReason)))
            throw new DomainException("INVALID_RESULT", "Every recommendation needs a level and the reason for it.");
    }

    private void EnsureInProgress()
    {
        if (Status != InterviewStatus.InProgress)
            throw new DomainException("INTERVIEW_NOT_IN_PROGRESS", "The interview is not in progress.");
    }

    private static InterviewMode ToInterviewMode(AnswerMode mode) =>
        mode == AnswerMode.Voice ? InterviewMode.Voice : InterviewMode.Text;
}

/// <summary>
/// One of the top 3 tracks as produced by the AI service or the fallback, in rank order, with the student's
/// level in that track and why.
/// </summary>
public sealed record TrackRecommendation(Guid TrackId, int MatchPercent, string Reason, TrackLevel Level, string LevelReason);
