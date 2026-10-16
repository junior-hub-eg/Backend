using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Learning;

namespace JuniorHub.Tests.Domain;

public sealed class LessonPathTests
{
    // Frontend Module 1 in the demo seed.
    private static readonly (string Title, TrackLevel Level)[] Lessons =
    [
        ("Variables", TrackLevel.Beginner),
        ("Functions", TrackLevel.Beginner),
        ("Conditions", TrackLevel.Intermediate),
        ("Functions with two inputs", TrackLevel.Advanced),
    ];

    [Theory]
    [InlineData(TrackLevel.Beginner, "Variables")]
    [InlineData(TrackLevel.Intermediate, "Conditions")]
    [InlineData(TrackLevel.Advanced, "Functions with two inputs")]
    public void A_student_starts_at_the_first_lesson_of_their_level(TrackLevel level, string firstLesson)
    {
        var path = LessonPath.FromLevel(Lessons, l => l.Level, level);

        Assert.Equal(firstLesson, path[0].Title);
        Assert.Equal(Lessons.Length - Array.FindIndex(Lessons, l => l.Title == firstLesson), path.Count);
    }

    [Fact]
    public void A_level_above_every_lesson_starts_at_the_last_lesson()
    {
        var beginnerOnly = Lessons.Take(2).ToArray();

        Assert.Equal(["Functions"], LessonPath.FromLevel(beginnerOnly, l => l.Level, TrackLevel.Advanced).Select(l => l.Title));
    }
}
