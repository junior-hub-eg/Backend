using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Learning;
using JuniorHub.Domain.Tracks;

namespace JuniorHub.Application.Learning;

/// <summary>Tracks (videos, quizzes, choosing one) and lessons. Entities returned for changes are tracked.</summary>
public interface ILearningRepository
{
    /// <summary>The 8 tracks in display order, with their video count.</summary>
    Task<IReadOnlyList<TrackListItem>> GetTracksAsync(CancellationToken cancellationToken);

    /// <summary>A track by code (any case), with its videos and quiz in order, or null.</summary>
    Task<Track?> GetTrackAsync(string code, CancellationToken cancellationToken);

    /// <summary>The top 3 of the student's latest completed interview, or none.</summary>
    Task<IReadOnlyList<RecommendationInfo>> GetLatestRecommendationsAsync(Guid studentId, CancellationToken cancellationToken);

    /// <summary>The tracks the student is learning now (Active), tracked.</summary>
    Task<IReadOnlyList<StudentTrack>> GetActiveStudentTracksAsync(Guid studentId, CancellationToken cancellationToken);

    /// <summary>The student's views of these videos, tracked.</summary>
    Task<IReadOnlyList<TrackVideoView>> GetVideoViewsAsync(Guid studentId, IReadOnlyCollection<Guid> videoIds, CancellationToken cancellationToken);

    Task<bool> HasPassedTrackQuizAsync(Guid studentId, Guid trackId, CancellationToken cancellationToken);

    /// <summary>The track's modules and lessons in order, with the grade of each lesson's school links.</summary>
    Task<IReadOnlyList<ModuleInfo>> GetModulesAsync(Guid trackId, CancellationToken cancellationToken);

    /// <summary>A lesson with its module, track, questions and school links (with badge), or null.</summary>
    Task<Lesson?> GetLessonAsync(Guid lessonId, CancellationToken cancellationToken);

    /// <summary>The student's progress in one lesson, tracked, or null when it was never opened.</summary>
    Task<LessonProgress?> GetProgressAsync(Guid studentId, Guid lessonId, CancellationToken cancellationToken);

    /// <summary>The student's progress per lesson id, for a list of lessons.</summary>
    Task<IReadOnlyDictionary<Guid, LessonProgressInfo>> GetProgressAsync(Guid studentId, IReadOnlyCollection<Guid> lessonIds, CancellationToken cancellationToken);

    Task<bool> HasBadgeAsync(Guid studentId, Guid badgeId, CancellationToken cancellationToken);

    /// <summary>The student's badges, newest first.</summary>
    Task<IReadOnlyList<EarnedBadgeInfo>> GetBadgesAsync(Guid studentId, CancellationToken cancellationToken);

    Task<bool> HasXpAsync(Guid studentId, XpReason reason, Guid sourceId, CancellationToken cancellationToken);

    /// <summary>The course levels whose exam the student has passed.</summary>
    Task<IReadOnlySet<(Guid ModuleId, TrackLevel Level)>> GetPassedLevelExamsAsync(
        Guid studentId, IReadOnlyCollection<Guid> moduleIds, CancellationToken cancellationToken);

    void Add(LevelExamAttempt attempt);
    void Add(StudentTrack studentTrack);
    void Add(TrackVideoView view);
    void Add(TrackQuizAttempt attempt);
    void Add(LessonProgress progress);
    void Add(StudentBadge badge);
    void Add(XpTransaction transaction);
    void Add(ActivityEvent activity);
}

public sealed record TrackListItem(Guid Id, string Code, string Name, string ShortDescription, string IconKey, bool HasLessons, int VideoCount);

public sealed record RecommendationInfo(Guid TrackId, int Rank, int MatchPercent, TrackLevel Level, string Reason);

/// <summary>A course of the track (decision of 21 Oct 2026) with its lessons in order.</summary>
public sealed record ModuleInfo(Guid Id, string Title, IReadOnlyList<LessonInfo> Lessons, string Summary = "", string IconKey = "");

/// <param name="LinkGrades">Grades of the school lessons this lesson links to (BR-09).</param>
public sealed record LessonInfo(Guid Id, string Title, string Concept, TrackLevel Level, int DurationSeconds, IReadOnlyList<int> LinkGrades);

public sealed record LessonProgressInfo(LessonStep CurrentStep, bool Done);

public sealed record EarnedBadgeInfo(string Code, string Name, BadgeType Type, string IconKey, DateTime EarnedUtc);
