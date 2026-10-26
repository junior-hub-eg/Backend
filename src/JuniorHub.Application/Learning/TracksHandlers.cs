using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Mentorship;
using JuniorHub.Domain.Mentorship;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Tracks;
using Microsoft.Extensions.Options;

namespace JuniorHub.Application.Learning;

/// <summary>FR-TRK-01: the 8 tracks with video count, the student's rank and match % from the latest interview, and what they learn.</summary>
public sealed class GetTracksHandler(ICurrentStudent currentStudent, ILearningRepository learning, IStudentRepository students)
{
    public async Task<Result<IReadOnlyList<TrackSummaryDto>>> HandleAsync(CancellationToken cancellationToken)
    {
        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;

        var tracks = await learning.GetTracksAsync(cancellationToken);
        var recommendations = (await learning.GetLatestRecommendationsAsync(student.Id, cancellationToken)).ToDictionary(r => r.TrackId);
        var learningIds = (await learning.GetActiveStudentTracksAsync(student.Id, cancellationToken)).Select(t => t.TrackId).ToHashSet();

        return tracks.Select(t => new TrackSummaryDto(t.Code, t.Name, t.ShortDescription, t.IconKey, t.HasLessons, t.VideoCount,
                recommendations.TryGetValue(t.Id, out var r) ? new TrackRecommendationDto(r.Rank, r.MatchPercent, r.Level.ToString(), r.Reason) : null,
                learningIds.Contains(t.Id), student.ActiveTrackId == t.Id))
            .ToList();
    }
}

public sealed record PublicTrackDto(
    string Code,
    string Name,
    string ShortDescription,
    string IconKey,
    bool HasLessons,
    int VideoCount);

/// <summary>Public tracks catalog for /courses and public visitors (Section 6).</summary>
public sealed class GetPublicTracksHandler(ILearningRepository learning)
{
    public async Task<IReadOnlyList<PublicTrackDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var tracks = await learning.GetTracksAsync(cancellationToken);
        return tracks.Select(t => new PublicTrackDto(
            t.Code, t.Name, t.ShortDescription, t.IconKey, t.HasLessons, t.VideoCount)).ToList();
    }
}

/// <summary>FR-TRK-02: a track's videos with the student's progress, and its quiz without answers.</summary>
public sealed class GetTrackHandler(ICurrentStudent currentStudent, ILearningRepository learning, ITrackChangeRequests? requests = null)
{
    public async Task<Result<TrackDetailDto>> HandleAsync(string code, CancellationToken cancellationToken)
    {
        var track = await learning.GetTrackAsync(code, cancellationToken);
        if (track is null) return LearningErrors.TrackNotFound;

        var views = (await learning.GetVideoViewsAsync(currentStudent.Id, track.Videos.Select(v => v.Id).ToList(), cancellationToken))
            .ToDictionary(v => v.TrackVideoId);
        var learningIds = (await learning.GetActiveStudentTracksAsync(currentStudent.Id, cancellationToken)).Select(t => t.TrackId);

        var videos = track.Videos.OrderBy(v => v.SortOrder)
            .Select(v => new TrackVideoDto(v.Id, v.Title, v.FileUrl, v.PosterUrl, v.DurationSeconds,
                views.TryGetValue(v.Id, out var view) ? view.WatchedPercent : 0, view?.IsCompleted ?? false))
            .ToList();
        var quiz = new TrackQuizDto(
            videos.Any(v => v.Completed),
            await learning.HasPassedTrackQuizAsync(currentStudent.Id, track.Id, cancellationToken),
            track.QuizQuestions.OrderBy(q => q.SortOrder).Select(q => new QuizQuestionDto(q.Id, q.Prompt, q.Options)).ToList());

        var requested = requests is not null && (await requests.FindPendingAsync(currentStudent.Id, cancellationToken))?.RequestedTrackId == track.Id;
        return new TrackDetailDto(track.Code, track.Name, track.ShortDescription, track.IconKey, track.HasLessons,
            learningIds.Contains(track.Id), videos, quiz, requested);
    }
}

/// <summary>FR-TRK-03: record how much of a video was watched. At 90% it is completed and awards XP once.</summary>
public sealed class RecordVideoProgressHandler(
    ICurrentStudent currentStudent,
    ILearningRepository learning,
    IStudentRepository students,
    IUnitOfWork unitOfWork,
    IXpRules xpRules,
    TimeProvider clock)
{
    public async Task<Result<VideoProgressDto>> HandleAsync(string code, Guid videoId, VideoProgressRequest request, CancellationToken cancellationToken)
    {
        if (request.Percent is < 0 or > 100) return LearningErrors.InvalidPercent;
        var track = await learning.GetTrackAsync(code, cancellationToken);
        var video = track?.Videos.FirstOrDefault(v => v.Id == videoId);
        if (track is null || video is null) return LearningErrors.VideoNotFound;
        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;

        var now = clock.GetUtcNow().UtcDateTime;
        var view = (await learning.GetVideoViewsAsync(student.Id, [video.Id], cancellationToken)).SingleOrDefault();
        if (view is null)
        {
            view = new TrackVideoView(student.Id, video.Id);
            learning.Add(view);
        }

        var xpAwarded = 0;
        if (view.RecordProgress(request.Percent, now) && !await learning.HasXpAsync(student.Id, XpReason.VideoWatched, video.Id, cancellationToken))
        {
            xpAwarded = await xpRules.PointsAsync(student.Id, XpReason.VideoWatched, cancellationToken);
            if (xpAwarded > 0) learning.Add(student.AwardXp(XpReason.VideoWatched, video.Id, xpAwarded, now));
        }
        student.RecordLearningDay(SchoolCalendar.Today(clock));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new VideoProgressDto(video.Id, view.WatchedPercent, view.IsCompleted, xpAwarded, student.TotalXp);
    }
}

/// <summary>
/// FR-TRK-04: grade the track quiz, only once a video of the track is completed. 2 of 3 is a pass; the first
/// pass awards XP. Every question comes back with its correct option and explanation.
/// </summary>
public sealed class SubmitTrackQuizHandler(
    ICurrentStudent currentStudent,
    ILearningRepository learning,
    IStudentRepository students,
    IUnitOfWork unitOfWork,
    IXpRules xpRules,
    TimeProvider clock)
{
    public async Task<Result<TrackQuizResultDto>> HandleAsync(string code, QuizAnswersRequest request, CancellationToken cancellationToken)
    {
        var track = await learning.GetTrackAsync(code, cancellationToken);
        if (track is null) return LearningErrors.TrackNotFound;
        var questions = track.QuizQuestions.OrderBy(q => q.SortOrder).ToList();
        if (request.Answers is null || request.Answers.Count != questions.Count) return LearningErrors.QuizAnswersInvalid;

        var views = await learning.GetVideoViewsAsync(currentStudent.Id, track.Videos.Select(v => v.Id).ToList(), cancellationToken);
        if (!views.Any(v => v.IsCompleted)) return LearningErrors.QuizLocked;
        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;

        var now = clock.GetUtcNow().UtcDateTime;
        var results = questions.Select((q, i) => new TrackQuizAnswerDto(q.Id, request.Answers[i], q.CorrectOptionIndex,
            request.Answers[i] == q.CorrectOptionIndex, q.Explanation)).ToList();
        var attempt = new TrackQuizAttempt(student.Id, track.Id, request.Answers, results.Count(r => r.Correct), questions.Count, now);
        learning.Add(attempt);

        var xpAwarded = 0;
        if (attempt.Passed && !await learning.HasXpAsync(student.Id, XpReason.TrackQuizPassed, track.Id, cancellationToken))
        {
            xpAwarded = await xpRules.PointsAsync(student.Id, XpReason.TrackQuizPassed, cancellationToken);
            if (xpAwarded > 0) learning.Add(student.AwardXp(XpReason.TrackQuizPassed, track.Id, xpAwarded, now));
            learning.Add(new ActivityEvent(student.Id, student.SchoolId, ActivityType.TrackQuizPassed, $"Passed the {track.Name} quiz", track.Id, now));
        }
        student.RecordLearningDay(SchoolCalendar.Today(clock));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new TrackQuizResultDto(attempt.Score, attempt.Total, attempt.Passed, xpAwarded, student.TotalXp, results);
    }
}

/// <summary>
/// FR-TRK-05 with several tracks at once (decision of 16 Oct 2026): start learning the track if the student is not
/// already, and put it in focus. The level comes from the latest interview (Beginner without one). Choosing the track
/// in focus again changes nothing. A student who already learns a track and asks for a new one sends a request the
/// admin decides on (26 Oct 2026); moving between the tracks they learn needs none.
/// </summary>
public sealed class SelectTrackHandler(
    ICurrentStudent currentStudent,
    ILearningRepository learning,
    IStudentRepository students,
    IMentorshipRepository mentorship,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    ITrackChangeRequests? requests = null,
    Admin.AdminNotifier? admins = null)
{
    public Task<Result<SelectTrackResponse>> HandleAsync(SelectTrackRequest request, CancellationToken cancellationToken) =>
        SelectAsync(request.TrackCode ?? "", null, cancellationToken);

    /// <param name="placementLevel">From the placement test: the student's level in this track, replacing any other.</param>
    public Task<Result<SelectTrackResponse>> SelectAsync(string trackCode, TrackLevel? placementLevel, CancellationToken cancellationToken) =>
        SelectForAsync(currentStudent.Id, trackCode, placementLevel, viaRequest: true, cancellationToken);

    /// <param name="viaRequest">True when the student asks: a new track while they learn one becomes a request. False when the admin approved it.</param>
    public async Task<Result<SelectTrackResponse>> SelectForAsync(
        Guid studentId, string trackCode, TrackLevel? placementLevel, bool viaRequest, CancellationToken cancellationToken)
    {
        var track = await learning.GetTrackAsync(trackCode, cancellationToken);
        if (track is null) return LearningErrors.TrackNotFound;
        var student = await students.GetWithUserAndSchoolAsync(studentId, cancellationToken);
        if (student is null) return StudentErrors.NotFound;

        var active = (await learning.GetActiveStudentTracksAsync(student.Id, cancellationToken)).ToList();
        var current = active.FirstOrDefault(t => t.TrackId == track.Id);
        var changed = student.ActiveTrackId != track.Id;
        var codes = (await learning.GetTracksAsync(cancellationToken)).ToDictionary(t => t.Id, t => t.Code);

        if (viaRequest && current is null && student.ActiveTrackId is { } focus && requests is not null)
        {
            // A new track for a student who learns one already: the admin decides; nothing changes until then.
            var asked = clock.GetUtcNow().UtcDateTime;
            var pending = await requests.FindPendingAsync(student.Id, cancellationToken);
            if (pending?.RequestedTrackId != track.Id)
            {
                pending?.Replace(asked);
                requests.Add(new TrackChangeRequest(student.Id, focus, track.Id, placementLevel, asked));
                await unitOfWork.SaveChangesAsync(cancellationToken);
                if (admins is not null)
                    await admins.NotifyAsync(NotificationType.TrackChangeRequested, "/admin/approvals", student.User?.FullName,
                        $"طلب طالب تغيير مساره إلى {track.Name}", $"A student asked to change their track to {track.Name}", cancellationToken);
            }
            var focusLevel = active.FirstOrDefault(t => t.TrackId == focus)?.Level ?? TrackLevel.Beginner;
            return new SelectTrackResponse(codes.GetValueOrDefault(focus, ""), focusLevel.ToString(), false,
                active.Select(t => codes[t.TrackId]).ToList(), null, track.Code);
        }

        if (current is null)
        {
            var recommendation = placementLevel is null
                ? (await learning.GetLatestRecommendationsAsync(student.Id, cancellationToken)).FirstOrDefault(r => r.TrackId == track.Id)
                : null;
            current = new StudentTrack(student.Id, track.Id,
                placementLevel is not null ? TrackChoiceSource.PlacementTest
                    : recommendation is null ? TrackChoiceSource.ManualChoice : TrackChoiceSource.Recommended,
                placementLevel ?? recommendation?.Level ?? TrackLevel.Beginner, clock.GetUtcNow().UtcDateTime);
            learning.Add(current);
            active.Add(current);
        }
        else if (placementLevel is { } level)
        {
            current.SetPlacementLevel(level);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        if (changed)
        {
            var switched = student.ActiveTrackId is not null;
            student.SetActiveTrack(track.Id);
            learning.Add(new ActivityEvent(student.Id, student.SchoolId, switched ? ActivityType.TrackSwitched : ActivityType.TrackChosen,
                switched ? $"Switched to the {track.Name} track" : $"Chose the {track.Name} track", track.Id, now));
        }
        // Also when the track did not change: a student who chose it before mentors were per track gets one now.
        var assigned = await AssignMentorAsync(student.Id, student.SchoolId, track.Id, now, cancellationToken);
        if (changed || placementLevel is not null || assigned is not null) await unitOfWork.SaveChangesAsync(cancellationToken);

        // The student got the track: a request for it is done.
        if (requests is not null && await requests.FindPendingAsync(student.Id, cancellationToken) is { } done && done.RequestedTrackId == track.Id)
        {
            done.Replace(now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        return new SelectTrackResponse(track.Code, current.Level.ToString(), changed, active.Select(t => codes[t.TrackId]).ToList(), assigned);
    }

    /// <summary>
    /// The student gets one of the new track's mentors when they have none in it (decisions of 20 and 21 Oct 2026: a
    /// mentor per track): the one with the fewest students now, then the best rated. They can change mentor later.
    /// Null when they already have one in the track or the track has none.
    /// </summary>
    private async Task<MentorDto?> AssignMentorAsync(Guid studentId, Guid? schoolId, Guid trackId, DateTime now, CancellationToken cancellationToken)
    {
        if ((await mentorship.GetAssignmentsAsync(studentId, cancellationToken)).Any(a => a.IsCurrent && a.TrackId == trackId)) return null;

        MentorInfo? best = null;
        var bestLoad = int.MaxValue;
        foreach (var mentor in await mentorship.GetMentorsAsync([trackId], cancellationToken)) // by rating, then name
        {
            var load = await mentorship.CountCurrentStudentsAsync(mentor.Id, cancellationToken);
            if (load < bestLoad) (best, bestLoad) = (mentor, load);
        }
        if (best is null) return null;

        mentorship.Add(new MentorAssignment(studentId, best.Id, trackId, now));
        mentorship.Add(new ActivityEvent(studentId, schoolId, ActivityType.MentorChosen, $"Matched with {best.FullName} as mentor", best.Id, now));
        return MentorDto.From(best, isMine: true);
    }
}

public static class LearningErrors
{
    public static readonly Error TrackNotFound = new("TRACK_NOT_FOUND", "We could not find this track.", ErrorType.NotFound);
    public static readonly Error VideoNotFound = new("VIDEO_NOT_FOUND", "We could not find this video in the track.", ErrorType.NotFound);
    public static readonly Error InvalidPercent = new("INVALID_PERCENT", "Watched percent must be from 0 to 100.", ErrorType.Validation);
    public static readonly Error QuizLocked = new("QUIZ_LOCKED", "Watch at least one video of this track to unlock the quiz.", ErrorType.Conflict);
    public static readonly Error QuizAnswersInvalid = new("QUIZ_ANSWERS_INVALID", "Answer every question once.", ErrorType.Validation);
    public static readonly Error NoActiveTrack = new("NO_ACTIVE_TRACK", "Choose a track first to see its lessons.", ErrorType.NotFound);
    public static readonly Error NoPlacementTest = new("NO_PLACEMENT_TEST", "This track has no placement test yet. Choose it to start from Beginner.", ErrorType.NotFound);
    public static readonly Error CourseNotFound = new("COURSE_NOT_FOUND", "We could not find this course in the track.", ErrorType.NotFound);
    public static readonly Error LevelLocked = new("LEVEL_LOCKED", "Finish the level before to open this one.", ErrorType.Forbidden);
    public static readonly Error LevelLessonsNotDone = new("LEVEL_LESSONS_NOT_DONE", "Finish every lesson of this level before its exam.", ErrorType.Conflict);
    public static readonly Error NoLevelExam = new("NO_LEVEL_EXAM", "This level has no exam yet.", ErrorType.NotFound);
    public static readonly Error LessonNotFound = new("LESSON_NOT_FOUND", "We could not find this lesson.", ErrorType.NotFound);
}

/// <param name="Recommendation">From the student's latest completed interview, when the track is in its top 3.</param>
/// <param name="IsLearning">The student is learning this track now.</param>
/// <param name="IsFocus">The track Courses opens (Student.ActiveTrackId).</param>
public sealed record TrackSummaryDto(
    string Code, string Name, string ShortDescription, string IconKey, bool HasLessons, int VideoCount,
    TrackRecommendationDto? Recommendation, bool IsLearning, bool IsFocus);

/// <param name="Level">Beginner, Intermediate or Advanced.</param>
public sealed record TrackRecommendationDto(int Rank, int MatchPercent, string Level, string Reason);

/// <param name="ChangeRequested">The student asked the admin to change to this track and waits for the answer.</param>
public sealed record TrackDetailDto(
    string Code, string Name, string ShortDescription, string IconKey, bool HasLessons, bool IsLearning,
    IReadOnlyList<TrackVideoDto> Videos, TrackQuizDto Quiz, bool ChangeRequested = false);

public sealed record TrackVideoDto(Guid Id, string Title, string FileUrl, string? PosterUrl, int DurationSeconds, int WatchedPercent, bool Completed);

/// <param name="Unlocked">At least one video of the track is completed.</param>
public sealed record TrackQuizDto(bool Unlocked, bool Passed, IReadOnlyList<QuizQuestionDto> Questions);

/// <summary>A question without its answer (DR-11).</summary>
public sealed record QuizQuestionDto(Guid Id, string Prompt, IReadOnlyList<string> Options);

public sealed record VideoProgressRequest(int Percent);
public sealed record VideoProgressDto(Guid VideoId, int WatchedPercent, bool Completed, int XpAwarded, int TotalXp);

/// <summary>The chosen option index per question, in question order.</summary>
public sealed record QuizAnswersRequest(List<int>? Answers);
public sealed record TrackQuizResultDto(int Score, int Total, bool Passed, int XpAwarded, int TotalXp, IReadOnlyList<TrackQuizAnswerDto> Results);
public sealed record TrackQuizAnswerDto(Guid QuestionId, int ChosenOptionIndex, int CorrectOptionIndex, bool Correct, string Explanation);

public sealed record SelectTrackRequest(string? TrackCode);

/// <param name="Focus">The track now in focus.</param>
/// <param name="Level">The student's level in it.</param>
/// <param name="Changed">False when the track was already in focus.</param>
/// <param name="Learning">Every track the student is learning now.</param>
/// <param name="AssignedMentor">The mentor of this track given to the student now, when they had none.</param>
/// <param name="RequestedTrack">Set when the choice became a request to the admin: the track asked for; nothing changed yet.</param>
public sealed record SelectTrackResponse(
    string Focus, string Level, bool Changed, IReadOnlyList<string> Learning, MentorDto? AssignedMentor = null, string? RequestedTrack = null);
