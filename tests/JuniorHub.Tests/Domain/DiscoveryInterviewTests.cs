using JuniorHub.Domain.Common;
using JuniorHub.Domain.Discovery;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Tests.Domain;

public sealed class DiscoveryInterviewTests
{
    private static readonly DateTime Now = new(2026, 10, 17, 9, 0, 0, DateTimeKind.Utc);

    private static DiscoveryInterview InterviewWithAnswers(int count, AnswerMode mode = AnswerMode.Voice)
    {
        var interview = new DiscoveryInterview(Guid.NewGuid(), Now);
        for (var i = 1; i <= count; i++)
        {
            interview.AskQuestion($"Question {i}?", QuestionSource.Ai, Now);
            interview.Answer(i, $"Answer {i}", mode, Now);
        }
        return interview;
    }

    private static TrackRecommendation[] TopThree() =>
    [
        new(Guid.NewGuid(), 86, "You enjoy seeing your work on screen.", TrackLevel.Beginner, "You are new to code."),
        new(Guid.NewGuid(), 74, "You like making things look good.", TrackLevel.Intermediate, "You have designed screens before."),
        new(Guid.NewGuid(), 61, "You like finding patterns.", TrackLevel.Beginner, "You are new to data."),
    ];

    [Fact]
    public void Questions_are_numbered_in_order_without_gaps()
    {
        var interview = InterviewWithAnswers(3);
        Assert.Equal([1, 2, 3], interview.Answers.Select(a => a.OrderIndex));
    }

    [Fact]
    public void A_new_question_needs_the_previous_one_answered()
    {
        var interview = new DiscoveryInterview(Guid.NewGuid(), Now);
        interview.AskQuestion("Q1?", QuestionSource.Ai, Now);

        var ex = Assert.Throws<DomainException>(() => interview.AskQuestion("Q2?", QuestionSource.Ai, Now));
        Assert.Equal("QUESTION_PENDING", ex.Code);
    }

    [Fact]
    public void No_more_than_ten_questions()
    {
        var interview = InterviewWithAnswers(10);

        Assert.True(interview.AllQuestionsAnswered);
        Assert.Throws<DomainException>(() => interview.AskQuestion("Q11?", QuestionSource.Ai, Now));
    }

    [Fact]
    public void Mode_becomes_mixed_when_voice_and_text_are_used()
    {
        var interview = InterviewWithAnswers(2, AnswerMode.Text);
        Assert.Equal(InterviewMode.Text, interview.Mode);

        interview.AskQuestion("Q3?", QuestionSource.Ai, Now);
        interview.Answer(3, "spoken", AnswerMode.Voice, Now);

        Assert.Equal(InterviewMode.Mixed, interview.Mode);
    }

    [Fact]
    public void Finishing_early_needs_five_answers()
    {
        Assert.False(InterviewWithAnswers(4).CanFinishEarly);
        Assert.True(InterviewWithAnswers(5).CanFinishEarly);
    }

    [Fact]
    public void Completing_stores_the_top_three_ranked()
    {
        var interview = InterviewWithAnswers(5);

        interview.Complete(TopThree(), "Summary.", ResultSource.Ai, "discovery_result@v1", "model", Now);

        Assert.Equal(InterviewStatus.Completed, interview.Status);
        Assert.Equal([1, 2, 3], interview.Recommendations.Select(r => r.Rank));
        Assert.Equal([86, 74, 61], interview.Recommendations.Select(r => r.MatchPercent));
        Assert.Equal([TrackLevel.Beginner, TrackLevel.Intermediate, TrackLevel.Beginner], interview.Recommendations.Select(r => r.Level));
    }

    [Fact]
    public void An_exploring_student_starts_every_track_at_beginner()
    {
        var interview = new DiscoveryInterview(Guid.NewGuid(), Now, path: DiscoveryPath.Exploring);
        interview.AskQuestion("Q1?", QuestionSource.Ai, Now);
        interview.Answer(1, "I do not know yet.", AnswerMode.Text, Now);

        interview.Complete(TopThree(), null, ResultSource.Ai, null, null, Now);

        Assert.All(interview.Recommendations, r => Assert.Equal(TrackLevel.Beginner, r.Level));
        Assert.All(interview.Recommendations, r => Assert.Equal(DiscoveryInterview.ExploringLevelReason, r.LevelReason));
    }

    [Fact]
    public void The_track_a_student_chose_must_come_first()
    {
        var top = TopThree();
        var interview = new DiscoveryInterview(Guid.NewGuid(), Now, path: DiscoveryPath.KnowsTrack, chosenTrackId: top[1].TrackId);

        Assert.Throws<DomainException>(() => interview.ApplyPathRules(top));
        Assert.Equal(top[1].TrackId, interview.ApplyPathRules([top[1] with { MatchPercent = 90 }, top[0], top[2]])[0].TrackId);
    }

    [Fact]
    public void Knowing_the_track_needs_the_track()
    {
        Assert.Throws<ArgumentException>(() => new DiscoveryInterview(Guid.NewGuid(), Now, path: DiscoveryPath.KnowsTrack));
        Assert.Throws<ArgumentException>(() => new DiscoveryInterview(Guid.NewGuid(), Now, path: DiscoveryPath.Unsure, chosenTrackId: Guid.NewGuid()));
    }

    [Fact]
    public void A_result_without_a_level_reason_is_rejected()
    {
        var top = TopThree();
        top[2] = top[2] with { LevelReason = " " };

        Assert.Throws<DomainException>(() => DiscoveryInterview.ValidateRecommendations(top));
    }

    [Fact]
    public void A_result_out_of_descending_order_is_rejected()
    {
        var top = TopThree();
        top[0] = top[0] with { MatchPercent = 50 };

        var ex = Assert.Throws<DomainException>(() => DiscoveryInterview.ValidateRecommendations(top));
        Assert.Equal("INVALID_RESULT", ex.Code);
    }

    [Fact]
    public void A_result_with_a_repeated_track_is_rejected()
    {
        var top = TopThree();
        top[1] = top[1] with { TrackId = top[0].TrackId };

        Assert.Throws<DomainException>(() => DiscoveryInterview.ValidateRecommendations(top));
    }

    [Fact]
    public void A_completed_interview_cannot_be_answered()
    {
        var interview = InterviewWithAnswers(5);
        interview.Complete(TopThree(), null, ResultSource.Fallback, null, null, Now);

        Assert.Throws<DomainException>(() => interview.AskQuestion("Q6?", QuestionSource.Ai, Now));
    }

    [Fact]
    public void Time_is_up_after_the_maximum_duration()
    {
        var interview = new DiscoveryInterview(Guid.NewGuid(), Now);
        Assert.False(interview.IsTimeUp(Now.AddMinutes(14), TimeSpan.FromMinutes(15)));
        Assert.True(interview.IsTimeUp(Now.AddMinutes(15), TimeSpan.FromMinutes(15)));
    }
}
