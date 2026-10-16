using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Learning;

/// <summary>
/// Where a student starts in a track, from their level (decision of 16 Oct 2026). Lessons below the level stay open
/// but are not where the student is sent next.
/// </summary>
public static class LessonPath
{
    /// <summary>The lessons from the starting point on: the first lesson at or above the level, and every lesson after it.</summary>
    public static IReadOnlyList<T> FromLevel<T>(IReadOnlyList<T> lessonsInOrder, Func<T, TrackLevel> levelOf, TrackLevel studentLevel)
    {
        var start = lessonsInOrder.ToList().FindIndex(l => levelOf(l) >= studentLevel);
        // A level above every lesson: start at the last lesson rather than nowhere.
        if (start < 0) start = Math.Max(0, lessonsInOrder.Count - 1);
        return lessonsInOrder.Skip(start).ToList();
    }
}
