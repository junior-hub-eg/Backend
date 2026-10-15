using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Learning;

/// <summary>A student's progress in one lesson. Created when the lesson is first opened (FR-LRN-02).</summary>
public sealed class LessonProgress : Entity
{
    private LessonProgress() { }

    public LessonProgress(Guid studentId, Guid lessonId, bool hasSchoolLink, DateTime startedUtc)
    {
        StudentId = studentId;
        LessonId = lessonId;
        CurrentStep = hasSchoolLink ? LessonStep.SchoolLink : LessonStep.Video;
        StartedUtc = startedUtc;
    }

    public Guid StudentId { get; private set; }
    public Guid LessonId { get; private set; }
    public Lesson Lesson { get; private set; } = null!;
    public LessonStep CurrentStep { get; private set; }
    public bool SchoolLinkDone { get; private set; }
    public bool VideoDone { get; private set; }
    public bool TryItDone { get; private set; }
    public int QuizAttempts { get; private set; }
    public DateTime StartedUtc { get; private set; }
    public DateTime? CompletedUtc { get; private set; }

    public bool IsDone => CompletedUtc is not null;

    /// <summary>
    /// Marks SchoolLink, Video or TryIt complete (FR-LRN-03). Repeating it changes nothing.
    /// <paramref name="hasSchoolLink"/> is whether the lesson shows a school link for this student's grade.
    /// </summary>
    public void CompleteStep(LessonStep step, bool hasSchoolLink)
    {
        switch (step)
        {
            case LessonStep.SchoolLink when !hasSchoolLink:
                throw new DomainException("STEP_NOT_AVAILABLE", "This lesson has no school link for the student's grade.");
            case LessonStep.SchoolLink:
                SchoolLinkDone = true;
                break;
            case LessonStep.Video:
                VideoDone = true;
                break;
            case LessonStep.TryIt:
                TryItDone = true;
                break;
            default:
                throw new DomainException("INVALID_STEP", "Only SchoolLink, Video and TryIt can be marked complete.");
        }

        if (!IsDone) CurrentStep = FirstOpenStep(hasSchoolLink);
    }

    /// <summary>
    /// Records a lesson quiz submission (FR-LRN-04). Returns true only the first time
    /// all answers are correct, which is when the lesson becomes Done.
    /// </summary>
    public bool RecordQuizAttempt(bool allCorrect, DateTime nowUtc)
    {
        QuizAttempts++;
        if (!allCorrect || IsDone) return false;
        CurrentStep = LessonStep.Done;
        CompletedUtc = nowUtc;
        return true;
    }

    private LessonStep FirstOpenStep(bool hasSchoolLink) =>
        hasSchoolLink && !SchoolLinkDone ? LessonStep.SchoolLink
        : !VideoDone ? LessonStep.Video
        : !TryItDone ? LessonStep.TryIt
        : LessonStep.Quiz;
}
