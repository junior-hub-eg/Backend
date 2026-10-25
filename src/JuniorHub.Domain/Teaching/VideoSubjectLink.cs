using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Teaching;

/// <summary>
/// A teacher links a track video to their subject (review notes of 25 Oct 2026): the video's 3-point summary, the link
/// the teacher chose or wrote, and a 2-question Quick Check. Students of the teacher's school and grade see it.
/// </summary>
public sealed class VideoSubjectLink : Entity
{
    public Guid TeacherId { get; set; }
    public Guid SchoolId { get; set; }
    public int Grade { get; set; }
    public Guid TrackVideoId { get; set; }
    public SchoolSubject Subject { get; set; }
    /// <summary>JSON array of the 3 summary points.</summary>
    public string SummaryJson { get; set; } = "[]";
    public string LinkTitle { get; set; } = "";
    public string LinkText { get; set; } = "";
    /// <summary>JSON array of questions with their options, right answer and explanation (never sent before answering).</summary>
    public string QuestionsJson { get; set; } = "[]";
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

/// <summary>A student's answers to a linked video's Quick Check; once per student and link.</summary>
public sealed class VideoLinkCheck : Entity
{
    public Guid LinkId { get; set; }
    public Guid StudentId { get; set; }
    public int Correct { get; set; }
    public int Total { get; set; }
    /// <summary>JSON array of the chosen option per question.</summary>
    public string AnswersJson { get; set; } = "[]";
    public DateTime AnsweredUtc { get; set; }
}
