using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Teaching;

/// <summary>
/// A grammar passage photographed or typed by a teacher or a student (review notes of 25 Oct 2026): the AI reads it,
/// splits it into sentences and parses each word. A teacher's passage stays a draft until they review it and publish it
/// to their classes; a student's own passage is for them only.
/// </summary>
public sealed class GrammarPassage : Entity
{
    public Guid OwnerId { get; set; }
    public bool ByTeacher { get; set; }
    /// <summary>The school and grade whose students see a published teacher passage.</summary>
    public Guid? SchoolId { get; set; }
    public int? Grade { get; set; }
    public string Title { get; set; } = "";
    public string SourceText { get; set; } = "";
    /// <summary>JSON array of parsed sentences (text and words with role, case, sign, explanation, color).</summary>
    public string SentencesJson { get; set; } = "[]";
    public bool IsPublished { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public DateTime? PublishedUtc { get; set; }
}

/// <summary>Where a student stands in one grammar topic: new, practising or mastered.</summary>
public sealed class GrammarProgress : Entity
{
    public Guid StudentId { get; set; }
    /// <summary>For example "inna" (إنّ وأخواتها).</summary>
    public string TopicKey { get; set; } = "";
    /// <summary>New, Practicing or Mastered.</summary>
    public string Status { get; set; } = "New";
    /// <summary>1 to 5: a right sentence makes the next one harder.</summary>
    public int Difficulty { get; set; } = 1;
    public int RightSentences { get; set; }
    public int WrongSentences { get; set; }
    /// <summary>The last Quick Check, out of 5; null before the first.</summary>
    public int? QuickCheckScore { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

/// <summary>
/// One thing the coach gave the student to answer: a sentence to parse (Kind "Sentence") or a Quick Check (Kind "Quiz").
/// The right answers stay here; the student gets the words or the questions only.
/// </summary>
public sealed class GrammarExercise : Entity
{
    public Guid StudentId { get; set; }
    public string TopicKey { get; set; } = "";
    public string Kind { get; set; } = "Sentence";
    /// <summary>The parsed sentence or the questions, with the answers.</summary>
    public string PayloadJson { get; set; } = "{}";
    public DateTime CreatedUtc { get; set; }
    public DateTime? AnsweredUtc { get; set; }
    /// <summary>Right words or right questions, after answering.</summary>
    public int? Score { get; set; }
    public int? Total { get; set; }
}

/// <summary>
/// A topic of the grammar coach's list (Grammar Coach user stories US-01, 26 Oct 2026). The admin adds and orders them;
/// each has the roles its practice sentences use, an optional video and the summary notes under it.
/// </summary>
public sealed class GrammarTopicEntry : Entity
{
    /// <summary>For example "kana"; stable, used by progress and exercises.</summary>
    public string Key { get; set; } = "";
    public string TitleAr { get; set; } = "";
    public string TitleEn { get; set; } = "";
    public string? DescriptionAr { get; set; }
    /// <summary>Comma separated, for example "فعل ناسخ,اسم كان,خبر كان".</summary>
    public string Roles { get; set; } = "";
    public string? VideoUrl { get; set; }
    /// <summary>A short vertical video of the topic (a YouTube Short or a TikTok), shown next to the lesson video.</summary>
    public string? ShortVideoUrl { get; set; }
    /// <summary>JSON array of short notes shown under the video ("ملاحظات مهمة").</summary>
    public string NotesJson { get; set; } = "[]";
    public int Order { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime UpdatedUtc { get; set; }

    public IReadOnlyList<string> RoleList() => Roles.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

/// <summary>
/// One word whose parsing a teacher changed before publishing (US-13/US-14): the AI's role and the teacher's, so the admin
/// sees which rules the AI gets wrong.
/// </summary>
public sealed class GrammarCorrection : Entity
{
    public Guid PassageId { get; set; }
    public Guid TeacherId { get; set; }
    public string Sentence { get; set; } = "";
    public string Word { get; set; } = "";
    public string AiRole { get; set; } = "";
    public string TeacherRole { get; set; } = "";
    public string? Note { get; set; }
    public DateTime CreatedUtc { get; set; }
}
