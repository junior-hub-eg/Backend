using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Interns;

/// <summary>
/// The monitor's review of one student in a review round of the squad's project (design M4, 26 Oct 2026): five scores
/// from 1 to 5, strengths, what to improve, and whether the student sees it. A draft until the mentor marks it done; the
/// round is closed when the squad decision is submitted.
/// </summary>
public sealed class StudentReview : Entity
{
    public const int TextMaxLength = 1000;

    private StudentReview() { }

    public StudentReview(Guid squadId, Guid studentId, Guid mentorId, int round, DateTime nowUtc)
    {
        if (round < 1) throw new DomainException("INVALID_ROUND", "The review round starts at 1.");
        SquadId = squadId;
        StudentId = studentId;
        MentorId = mentorId;
        Round = round;
        UpdatedUtc = nowUtc;
    }

    public Guid SquadId { get; private set; }
    public Guid StudentId { get; private set; }
    public Guid MentorId { get; private set; }
    public int Round { get; private set; }
    public int? QualityOfWork { get; private set; }
    public int? DeliveredOnTime { get; private set; }
    public int? Teamwork { get; private set; }
    public int? Communication { get; private set; }
    public int? RoleSkills { get; private set; }
    public string? Strengths { get; private set; }
    public string? ToImprove { get; private set; }
    public bool ShareWithStudent { get; private set; } = true;
    public bool IsDone { get; private set; }
    public DateTime UpdatedUtc { get; private set; }
    /// <summary>When the squad decision of this round was submitted; the review cannot change after that.</summary>
    public DateTime? SubmittedUtc { get; private set; }

    public IReadOnlyList<int?> Scores => [QualityOfWork, DeliveredOnTime, Teamwork, Communication, RoleSkills];

    public bool HasAllScores => Scores.All(s => s is not null);

    /// <summary>The average of the given scores, or null when none is given.</summary>
    public decimal? Overall => Scores.Any(s => s is not null) ? Math.Round((decimal)Scores.Where(s => s is not null).Average(s => s!.Value), 1) : null;

    public void Save(int? quality, int? onTime, int? teamwork, int? communication, int? roleSkills, string? strengths, string? toImprove,
        bool share, bool done, DateTime nowUtc)
    {
        if (SubmittedUtc is not null) throw new DomainException("REVIEW_SUBMITTED", "This review round is already submitted.");
        int?[] scores = [quality, onTime, teamwork, communication, roleSkills];
        if (scores.Any(s => s is < 1 or > 5)) throw new DomainException("INVALID_SCORE", "Scores go from 1 to 5.");
        strengths = Clean(strengths);
        toImprove = Clean(toImprove);
        if (done && (scores.Any(s => s is null) || strengths is null))
            throw new DomainException("REVIEW_INCOMPLETE", "Score every criterion and write at least one strength.");
        (QualityOfWork, DeliveredOnTime, Teamwork, Communication, RoleSkills) = (quality, onTime, teamwork, communication, roleSkills);
        Strengths = strengths;
        ToImprove = toImprove;
        ShareWithStudent = share;
        IsDone = done;
        UpdatedUtc = nowUtc;
    }

    public void Submit(DateTime nowUtc) => SubmittedUtc ??= nowUtc;

    private static string? Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = text.Trim();
        if (text.Length > TextMaxLength) throw new DomainException("TEXT_TOO_LONG", $"Keep it under {TextMaxLength} characters.");
        return text;
    }
}
