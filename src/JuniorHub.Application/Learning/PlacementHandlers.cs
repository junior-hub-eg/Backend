using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Tracks;

namespace JuniorHub.Application.Learning;

/// <summary>The placement test's questions for each track (fixed content, no AI).</summary>
public interface IPlacementQuestions
{
    /// <summary>The track's questions in test order, or none when the track has no test.</summary>
    IReadOnlyList<PlacementQuestion> For(string trackCode);
}

public sealed record PlacementQuestion(string Id, TrackLevel Level, string Prompt, IReadOnlyList<string> Options, int CorrectOptionIndex, string Explanation);

/// <summary>"I know my track": the track's technical questions, without the answers.</summary>
public sealed class GetPlacementTestHandler(ILearningRepository learning, IPlacementQuestions placement)
{
    public async Task<Result<PlacementTestDto>> HandleAsync(string code, CancellationToken cancellationToken)
    {
        var track = await learning.GetTrackAsync(code, cancellationToken);
        if (track is null) return LearningErrors.TrackNotFound;
        var questions = placement.For(track.Code);
        if (questions.Count == 0) return LearningErrors.NoPlacementTest;

        return new PlacementTestDto(track.Code, track.Name, questions.Select(q => new PlacementQuestionDto(q.Id, q.Prompt, q.Options)).ToList());
    }
}

/// <summary>
/// Grades the placement test, finds the level (<see cref="PlacementLevel"/>), and starts the track at that level: the
/// track goes in focus and a student without a mentor gets one of its mentors. Taking it again sets the new level.
/// </summary>
public sealed class SubmitPlacementTestHandler(ILearningRepository learning, IPlacementQuestions placement, SelectTrackHandler selectTrack)
{
    public async Task<Result<PlacementResultDto>> HandleAsync(string code, QuizAnswersRequest request, CancellationToken cancellationToken)
    {
        var track = await learning.GetTrackAsync(code, cancellationToken);
        if (track is null) return LearningErrors.TrackNotFound;
        var questions = placement.For(track.Code);
        if (questions.Count == 0) return LearningErrors.NoPlacementTest;
        if (request.Answers is null || request.Answers.Count != questions.Count) return LearningErrors.QuizAnswersInvalid;

        var results = questions.Select((q, i) => new PlacementAnswerDto(q.Id, request.Answers[i] == q.CorrectOptionIndex, q.CorrectOptionIndex, q.Explanation)).ToList();
        var level = PlacementLevel.From(questions.Zip(results, (q, r) => (q.Level, r.Correct)));

        var selected = await selectTrack.SelectAsync(track.Code, level, cancellationToken);
        if (!selected.IsSuccess) return selected.Error!;

        return new PlacementResultDto(track.Code, track.Name, level.ToString(), results.Count(r => r.Correct), results.Count, results, selected.Value!);
    }
}

public sealed record PlacementTestDto(string TrackCode, string TrackName, IReadOnlyList<PlacementQuestionDto> Questions);

/// <summary>A question without its answer or level.</summary>
public sealed record PlacementQuestionDto(string Id, string Prompt, IReadOnlyList<string> Options);

/// <param name="Level">Beginner, Intermediate or Advanced: where the student starts in the track.</param>
/// <param name="Track">The track the student now learns, in focus, with any mentor given now.</param>
public sealed record PlacementResultDto(
    string TrackCode, string TrackName, string Level, int Score, int Total, IReadOnlyList<PlacementAnswerDto> Results, SelectTrackResponse Track);

public sealed record PlacementAnswerDto(string QuestionId, bool Correct, int CorrectOptionIndex, string Explanation);
