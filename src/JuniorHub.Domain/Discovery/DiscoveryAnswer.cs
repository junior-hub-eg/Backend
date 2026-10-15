using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Discovery;

/// <summary>
/// One question and its answer in an interview. There is no audio property:
/// audio is never stored (BR-05, DR-08).
/// </summary>
public sealed class DiscoveryAnswer : Entity
{
    private DiscoveryAnswer() { }

    internal DiscoveryAnswer(Guid interviewId, int orderIndex, string questionText, QuestionSource source, DateTime askedUtc)
    {
        if (string.IsNullOrWhiteSpace(questionText)) throw new ArgumentException("Question text is required.", nameof(questionText));

        InterviewId = interviewId;
        OrderIndex = orderIndex;
        QuestionText = questionText;
        QuestionSource = source;
        AskedUtc = askedUtc;
    }

    public Guid InterviewId { get; private set; }

    /// <summary>1 to 10, without gaps (DR-07).</summary>
    public int OrderIndex { get; private set; }
    public string QuestionText { get; private set; } = "";
    public QuestionSource QuestionSource { get; private set; }
    public AnswerMode? AnswerMode { get; private set; }
    public string? Transcript { get; private set; }
    public DateTime AskedUtc { get; private set; }
    public DateTime? AnsweredUtc { get; private set; }

    public bool IsAnswered => AnsweredUtc is not null;

    internal void SetAnswer(string transcript, AnswerMode mode, DateTime answeredUtc)
    {
        if (string.IsNullOrWhiteSpace(transcript)) throw new DomainException("EMPTY_ANSWER", "The answer is empty.");
        Transcript = transcript.Trim();
        AnswerMode = mode;
        AnsweredUtc = answeredUtc;
    }
}
