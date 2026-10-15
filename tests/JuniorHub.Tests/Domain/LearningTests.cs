using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Learning;
using JuniorHub.Domain.Tracks;

namespace JuniorHub.Tests.Domain;

public sealed class LearningTests
{
    private static readonly DateTime Now = new(2026, 10, 17, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void A_linked_lesson_starts_at_the_school_link()
    {
        Assert.Equal(LessonStep.SchoolLink, new LessonProgress(Guid.NewGuid(), Guid.NewGuid(), hasSchoolLink: true, Now).CurrentStep);
        Assert.Equal(LessonStep.Video, new LessonProgress(Guid.NewGuid(), Guid.NewGuid(), hasSchoolLink: false, Now).CurrentStep);
    }

    [Fact]
    public void Completing_steps_moves_to_the_quiz_and_repeating_has_no_effect()
    {
        var progress = new LessonProgress(Guid.NewGuid(), Guid.NewGuid(), hasSchoolLink: true, Now);

        progress.CompleteStep(LessonStep.SchoolLink, true);
        progress.CompleteStep(LessonStep.Video, true);
        progress.CompleteStep(LessonStep.Video, true);
        progress.CompleteStep(LessonStep.TryIt, true);

        Assert.Equal(LessonStep.Quiz, progress.CurrentStep);
    }

    [Fact]
    public void The_school_link_step_is_refused_for_an_unlinked_lesson()
    {
        var progress = new LessonProgress(Guid.NewGuid(), Guid.NewGuid(), hasSchoolLink: false, Now);
        Assert.Throws<DomainException>(() => progress.CompleteStep(LessonStep.SchoolLink, false));
    }

    [Fact]
    public void Passing_the_quiz_finishes_the_lesson_once()
    {
        var progress = new LessonProgress(Guid.NewGuid(), Guid.NewGuid(), hasSchoolLink: false, Now);

        Assert.False(progress.RecordQuizAttempt(allCorrect: false, Now));
        Assert.True(progress.RecordQuizAttempt(allCorrect: true, Now));
        Assert.False(progress.RecordQuizAttempt(allCorrect: true, Now));

        Assert.Equal(LessonStep.Done, progress.CurrentStep);
        Assert.Equal(3, progress.QuizAttempts);
    }

    [Fact]
    public void A_video_counts_as_watched_once_at_ninety_percent()
    {
        var view = new TrackVideoView(Guid.NewGuid(), Guid.NewGuid());

        Assert.False(view.RecordProgress(60, Now));
        Assert.True(view.RecordProgress(90, Now));
        Assert.False(view.RecordProgress(100, Now));
        Assert.False(view.RecordProgress(10, Now));

        Assert.Equal(100, view.WatchedPercent);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public void A_track_quiz_passes_at_two_of_three(int score, bool passed)
    {
        var attempt = new TrackQuizAttempt(Guid.NewGuid(), Guid.NewGuid(), [0, 1, 2], score, 3, Now);
        Assert.Equal(passed, attempt.Passed);
    }
}
