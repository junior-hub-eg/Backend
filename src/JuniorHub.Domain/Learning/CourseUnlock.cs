using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Learning;

public enum CourseStatus
{
    Locked,
    Open,
    Done,
}

public enum LevelStatus
{
    /// <summary>Earlier levels or the course before are not finished.</summary>
    Locked,

    /// <summary>The student learns this level now.</summary>
    Open,

    /// <summary>Every lesson is done and the exam is passed.</summary>
    Done,

    /// <summary>Below the student's level from the placement test: open to review, not needed to go on.</summary>
    Skipped,
}

/// <summary>One level of a course as the rule sees it.</summary>
/// <param name="HasExam">False when the level has no exam yet: finishing its lessons is enough.</param>
public sealed record LevelState(TrackLevel Level, int Lessons, int LessonsDone, bool HasExam, bool ExamPassed)
{
    public bool Finished => LessonsDone >= Lessons && (!HasExam || ExamPassed);
}

public sealed record CourseState(IReadOnlyList<LevelState> Levels);

public sealed record CourseResult(CourseStatus Status, IReadOnlyList<LevelStatus> Levels);

/// <summary>
/// The course and level locks (decision of 21 Oct 2026). A track's courses open in order: the next course opens when
/// every level of the one before is Done or Skipped. Inside an open course, a level opens when the level before is
/// finished (its lessons done and its exam passed). Levels below the student's level are Skipped.
/// </summary>
public static class CourseUnlock
{
    public static IReadOnlyList<CourseResult> Evaluate(IReadOnlyList<CourseState> courses, TrackLevel studentLevel)
    {
        var results = new List<CourseResult>();
        var previousDone = true;
        foreach (var course in courses)
        {
            var levels = new List<LevelStatus>();
            var previousLevelFinished = true;
            foreach (var level in course.Levels.OrderBy(l => l.Level))
            {
                LevelStatus status;
                if (!previousDone) status = LevelStatus.Locked;
                else if (level.Finished) status = LevelStatus.Done;
                else if (level.Level < studentLevel) status = LevelStatus.Skipped;
                else status = previousLevelFinished ? LevelStatus.Open : LevelStatus.Locked;

                levels.Add(status);
                previousLevelFinished = status is LevelStatus.Done or LevelStatus.Skipped;
            }

            var done = levels.Count > 0 && levels.All(s => s is LevelStatus.Done or LevelStatus.Skipped);
            results.Add(new CourseResult(!previousDone ? CourseStatus.Locked : done ? CourseStatus.Done : CourseStatus.Open, levels));
            previousDone = done;
        }
        return results;
    }

    /// <summary>Whether a lesson of this level can be opened.</summary>
    public static bool IsReachable(LevelStatus status) => status is not LevelStatus.Locked;
}
