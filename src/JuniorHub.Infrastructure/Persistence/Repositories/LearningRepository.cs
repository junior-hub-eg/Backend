using JuniorHub.Application.Learning;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Learning;
using JuniorHub.Domain.Tracks;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class LearningRepository(JuniorHubDbContext db) : ILearningRepository
{
    public async Task<IReadOnlyList<TrackListItem>> GetTracksAsync(CancellationToken cancellationToken) =>
        await db.Tracks.AsNoTracking().OrderBy(t => t.SortOrder)
            .Select(t => new TrackListItem(t.Id, t.Code, t.Name, t.ShortDescription, t.IconKey, t.HasLessons, t.Videos.Count))
            .ToListAsync(cancellationToken);

    public Task<Track?> GetTrackAsync(string code, CancellationToken cancellationToken)
    {
        var normalized = code.Trim().ToUpperInvariant();
        return db.Tracks.AsNoTracking().Include(t => t.Videos).Include(t => t.QuizQuestions).AsSplitQuery()
            .SingleOrDefaultAsync(t => t.Code == normalized, cancellationToken);
    }

    public async Task<IReadOnlyList<RecommendationInfo>> GetLatestRecommendationsAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var latest = await db.DiscoveryInterviews.AsNoTracking()
            .Where(i => i.StudentId == studentId && i.Status == InterviewStatus.Completed)
            .OrderByDescending(i => i.CompletedUtc)
            .Select(i => (Guid?)i.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (latest is null) return [];

        return await db.DiscoveryRecommendations.AsNoTracking()
            .Where(r => r.InterviewId == latest)
            .OrderBy(r => r.Rank)
            .Select(r => new RecommendationInfo(r.TrackId, r.Rank, r.MatchPercent, r.Level, r.Reason))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<StudentTrack>> GetActiveStudentTracksAsync(Guid studentId, CancellationToken cancellationToken) =>
        await db.StudentTracks.Where(t => t.StudentId == studentId && t.Status == StudentTrackStatus.Active)
            .OrderBy(t => t.SelectedUtc)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TrackVideoView>> GetVideoViewsAsync(Guid studentId, IReadOnlyCollection<Guid> videoIds, CancellationToken cancellationToken) =>
        await db.TrackVideoViews.Where(v => v.StudentId == studentId && videoIds.Contains(v.TrackVideoId)).ToListAsync(cancellationToken);

    public Task<bool> HasPassedTrackQuizAsync(Guid studentId, Guid trackId, CancellationToken cancellationToken) =>
        db.TrackQuizAttempts.AnyAsync(a => a.StudentId == studentId && a.TrackId == trackId && a.Passed, cancellationToken);

    public async Task<IReadOnlyList<ModuleInfo>> GetModulesAsync(Guid trackId, CancellationToken cancellationToken)
    {
        var modules = await db.Modules.AsNoTracking()
            .Where(m => m.TrackId == trackId)
            .OrderBy(m => m.SortOrder)
            .Select(m => new
            {
                m.Id,
                m.Title,
                m.Summary,
                m.IconKey,
                Lessons = m.Lessons.OrderBy(l => l.SortOrder)
                    .Select(l => new { l.Id, l.Title, l.Concept, l.Level, l.DurationSeconds, Grades = l.Links.Select(k => k.SchoolLesson.Grade).ToList() })
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        return modules.Select(m => new ModuleInfo(m.Id, m.Title,
            m.Lessons.Select(l => new LessonInfo(l.Id, l.Title, l.Concept, l.Level, l.DurationSeconds, l.Grades)).ToList(), m.Summary, m.IconKey)).ToList();
    }

    public async Task<IReadOnlySet<(Guid ModuleId, TrackLevel Level)>> GetPassedLevelExamsAsync(
        Guid studentId, IReadOnlyCollection<Guid> moduleIds, CancellationToken cancellationToken)
    {
        var passed = await db.LevelExamAttempts.AsNoTracking()
            .Where(a => a.StudentId == studentId && a.Passed && moduleIds.Contains(a.ModuleId))
            .Select(a => new { a.ModuleId, a.Level })
            .Distinct()
            .ToListAsync(cancellationToken);
        return passed.Select(a => (a.ModuleId, a.Level)).ToHashSet();
    }

    public Task<Lesson?> GetLessonAsync(Guid lessonId, CancellationToken cancellationToken) =>
        db.Lessons.AsNoTracking()
            .Include(l => l.Module).ThenInclude(m => m.Track)
            .Include(l => l.Questions)
            .Include(l => l.Links).ThenInclude(k => k.SchoolLesson)
            .Include(l => l.Links).ThenInclude(k => k.Badge)
            .AsSplitQuery()
            .SingleOrDefaultAsync(l => l.Id == lessonId, cancellationToken);

    public Task<LessonProgress?> GetProgressAsync(Guid studentId, Guid lessonId, CancellationToken cancellationToken) =>
        db.LessonProgress.SingleOrDefaultAsync(p => p.StudentId == studentId && p.LessonId == lessonId, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, LessonProgressInfo>> GetProgressAsync(
        Guid studentId, IReadOnlyCollection<Guid> lessonIds, CancellationToken cancellationToken) =>
        await db.LessonProgress.AsNoTracking()
            .Where(p => p.StudentId == studentId && lessonIds.Contains(p.LessonId))
            .ToDictionaryAsync(p => p.LessonId, p => new LessonProgressInfo(p.CurrentStep, p.CompletedUtc != null), cancellationToken);

    public Task<bool> HasBadgeAsync(Guid studentId, Guid badgeId, CancellationToken cancellationToken) =>
        db.StudentBadges.AnyAsync(b => b.StudentId == studentId && b.BadgeId == badgeId, cancellationToken);

    public async Task<IReadOnlyList<EarnedBadgeInfo>> GetBadgesAsync(Guid studentId, CancellationToken cancellationToken) =>
        await db.StudentBadges.AsNoTracking()
            .Where(b => b.StudentId == studentId)
            .OrderByDescending(b => b.EarnedUtc)
            .Select(b => new EarnedBadgeInfo(b.Badge.Code, b.Badge.Name, b.Badge.Type, b.Badge.IconKey, b.EarnedUtc))
            .ToListAsync(cancellationToken);

    public Task<bool> HasXpAsync(Guid studentId, XpReason reason, Guid sourceId, CancellationToken cancellationToken) =>
        db.XpTransactions.AnyAsync(x => x.StudentId == studentId && x.Reason == reason && x.SourceId == sourceId, cancellationToken);

    public void Add(StudentTrack studentTrack) => db.StudentTracks.Add(studentTrack);
    public void Add(TrackVideoView view) => db.TrackVideoViews.Add(view);
    public void Add(TrackQuizAttempt attempt) => db.TrackQuizAttempts.Add(attempt);
    public void Add(LevelExamAttempt attempt) => db.LevelExamAttempts.Add(attempt);
    public void Add(LessonProgress progress) => db.LessonProgress.Add(progress);
    public void Add(StudentBadge badge) => db.StudentBadges.Add(badge);
    public void Add(XpTransaction transaction) => db.XpTransactions.Add(transaction);
    public void Add(ActivityEvent activity) => db.ActivityEvents.Add(activity);
}
