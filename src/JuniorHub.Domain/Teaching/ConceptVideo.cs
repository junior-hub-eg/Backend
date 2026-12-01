using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Teaching;

/// <summary>
/// A short recorded video about an AI concept, for example Computer Vision (teacher's "AI Integration" page, 30 Oct 2026).
/// The AI reads its transcript once per language and the 3-point summary is kept here.
/// </summary>
public sealed class ConceptVideo : Entity
{
    /// <summary>For example "computer-vision"; stable.</summary>
    public string Key { get; set; } = "";

    /// <summary>English; the page translates it.</summary>
    public string Title { get; set; } = "";
    public string VideoUrl { get; set; } = "";
    public int Minutes { get; set; }

    /// <summary>The video's text, which the AI summarizes. A video without one shows as "coming soon".</summary>
    public string Transcript { get; set; } = "";
    public bool IsAvailable { get; set; }
    public int Order { get; set; }

    /// <summary>JSON array of the 3 points (what it is, how it works, where it is used), written by the AI the first time.</summary>
    public string? SummaryArJson { get; set; }
    public string? SummaryEnJson { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

/// <summary>
/// A teacher's link of a concept video to their subject: the summary, the link they approved or wrote, and the students'
/// 2-question Quick Check. A draft until the teacher publishes it to some of their classes.
/// </summary>
public sealed class ConceptLesson : Entity
{
    public Guid TeacherId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid ConceptVideoId { get; set; }
    public SchoolSubject Subject { get; set; }

    /// <summary>The grade the AI wrote the ideas and the questions for.</summary>
    public int Grade { get; set; }

    /// <summary>"ar" or "en": the language of the summary, the link and the questions.</summary>
    public string Language { get; set; } = "ar";
    public string SummaryJson { get; set; } = "[]";
    public string LinkText { get; set; } = "";

    /// <summary>One of the AI's ideas, or written by the teacher.</summary>
    public bool FromAi { get; set; }

    /// <summary>JSON array of questions with their options, right answer and explanation (never sent to students before answering).</summary>
    public string QuestionsJson { get; set; } = "[]";
    public DateTime CreatedUtc { get; set; }
    public DateTime? PublishedUtc { get; set; }
}

/// <summary>A class a concept lesson was published to.</summary>
public sealed class ConceptLessonClass : Entity
{
    public Guid LessonId { get; set; }
    public Guid ClassId { get; set; }
}

/// <summary>A student's answers to a concept lesson's Quick Check; once per student and lesson.</summary>
public sealed class ConceptLessonCheck : Entity
{
    public Guid LessonId { get; set; }
    public Guid StudentId { get; set; }
    public int Correct { get; set; }
    public int Total { get; set; }

    /// <summary>JSON array of the chosen option per question.</summary>
    public string AnswersJson { get; set; } = "[]";
    public int XpAwarded { get; set; }
    public DateTime AnsweredUtc { get; set; }
}
