using JuniorHub.Application.TeachingAi;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;
using JuniorHub.Domain.Teaching;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class TeachingAiRepository(JuniorHubDbContext db) : ITeachingAiRepository
{
    private IQueryable<TrackVideoRow> Videos() => db.TrackVideos.AsNoTracking()
        .OrderBy(v => v.Track.SortOrder).ThenBy(v => v.SortOrder)
        .Select(v => new TrackVideoRow(v.Id, v.Track.Code, v.Track.Name, v.Title, v.FileUrl, v.PosterUrl, v.DurationSeconds));

    public async Task<IReadOnlyList<TrackVideoRow>> GetTrackVideosAsync(CancellationToken cancellationToken) =>
        await Videos().ToListAsync(cancellationToken);

    public Task<TrackVideoRow?> GetTrackVideoAsync(Guid videoId, CancellationToken cancellationToken) =>
        db.TrackVideos.AsNoTracking().Where(v => v.Id == videoId)
            .Select(v => new TrackVideoRow(v.Id, v.Track.Code, v.Track.Name, v.Title, v.FileUrl, v.PosterUrl, v.DurationSeconds))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<VideoSubjectLink>> GetLinksByTeacherAsync(Guid teacherId, CancellationToken cancellationToken) =>
        await db.VideoSubjectLinks.AsNoTracking().Where(l => l.TeacherId == teacherId).OrderByDescending(l => l.CreatedUtc).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<VideoSubjectLink>> GetLinksForAsync(Guid schoolId, int grade, CancellationToken cancellationToken) =>
        await db.VideoSubjectLinks.AsNoTracking().Where(l => l.SchoolId == schoolId && l.Grade == grade)
            .OrderByDescending(l => l.CreatedUtc).ToListAsync(cancellationToken);

    public Task<VideoSubjectLink?> FindLinkAsync(Guid linkId, CancellationToken cancellationToken) =>
        db.VideoSubjectLinks.SingleOrDefaultAsync(l => l.Id == linkId, cancellationToken);

    public async Task<IReadOnlyList<VideoLinkCheck>> GetChecksAsync(Guid studentId, IReadOnlyCollection<Guid> linkIds, CancellationToken cancellationToken) =>
        await db.VideoLinkChecks.AsNoTracking().Where(c => c.StudentId == studentId && linkIds.Contains(c.LinkId)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

    public async Task<IReadOnlyList<GrammarPassage>> GetPassagesByOwnerAsync(Guid ownerId, CancellationToken cancellationToken) =>
        await db.GrammarPassages.AsNoTracking().Where(p => p.OwnerId == ownerId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<GrammarPassage>> GetPublishedPassagesAsync(Guid schoolId, int grade, CancellationToken cancellationToken) =>
        await db.GrammarPassages.AsNoTracking()
            .Where(p => p.ByTeacher && p.IsPublished && p.SchoolId == schoolId && p.Grade == grade).ToListAsync(cancellationToken);

    public Task<GrammarPassage?> FindPassageAsync(Guid passageId, CancellationToken cancellationToken) =>
        db.GrammarPassages.SingleOrDefaultAsync(p => p.Id == passageId, cancellationToken);

    public async Task<IReadOnlyList<GrammarProgress>> GetProgressAsync(Guid studentId, CancellationToken cancellationToken) =>
        await db.GrammarProgress.AsNoTracking().Where(p => p.StudentId == studentId).ToListAsync(cancellationToken);

    public Task<GrammarProgress?> FindProgressAsync(Guid studentId, string topicKey, CancellationToken cancellationToken) =>
        db.GrammarProgress.SingleOrDefaultAsync(p => p.StudentId == studentId && p.TopicKey == topicKey, cancellationToken);

    public Task<GrammarExercise?> FindExerciseAsync(Guid exerciseId, Guid studentId, CancellationToken cancellationToken) =>
        db.GrammarExercises.SingleOrDefaultAsync(e => e.Id == exerciseId && e.StudentId == studentId, cancellationToken);

    public Task<Student?> FindStudentAsync(Guid studentId, CancellationToken cancellationToken) =>
        db.Students.SingleOrDefaultAsync(s => s.Id == studentId, cancellationToken);

    public Task<bool> HasXpAsync(Guid studentId, XpReason reason, Guid sourceId, CancellationToken cancellationToken) =>
        db.XpTransactions.AnyAsync(x => x.StudentId == studentId && x.Reason == reason && x.SourceId == sourceId, cancellationToken);

    public async Task<IReadOnlyList<GrammarTopicEntry>> GetTopicsAsync(CancellationToken cancellationToken) =>
        await db.GrammarTopics.AsNoTracking().ToListAsync(cancellationToken);

    public Task<GrammarTopicEntry?> FindTopicAsync(Guid topicId, CancellationToken cancellationToken) =>
        db.GrammarTopics.SingleOrDefaultAsync(t => t.Id == topicId, cancellationToken);

    public async Task<IReadOnlyDictionary<(string Key, string Status), int>> CountProgressByTopicAsync(CancellationToken cancellationToken) =>
        (await db.GrammarProgress.AsNoTracking().GroupBy(p => new { p.TopicKey, p.Status })
            .Select(g => new { g.Key.TopicKey, g.Key.Status, Count = g.Count() }).ToListAsync(cancellationToken))
            .ToDictionary(x => (x.TopicKey, x.Status), x => x.Count);

    public async Task<IReadOnlyList<GrammarCorrection>> GetCorrectionsAsync(CancellationToken cancellationToken) =>
        await db.GrammarCorrections.AsNoTracking().ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string>> GetPassageTitlesAsync(IReadOnlyCollection<Guid> passageIds, CancellationToken cancellationToken) =>
        await db.GrammarPassages.AsNoTracking().Where(p => passageIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Title, cancellationToken);

    public async Task<IReadOnlyList<ConceptVideo>> GetConceptVideosAsync(CancellationToken cancellationToken) =>
        await db.ConceptVideos.OrderBy(v => v.Order).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ConceptLesson>> GetConceptLessonsByTeacherAsync(Guid teacherId, CancellationToken cancellationToken) =>
        await db.ConceptLessons.AsNoTracking().Where(l => l.TeacherId == teacherId).OrderByDescending(l => l.CreatedUtc).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ConceptLesson>> GetPublishedConceptLessonsAsync(IReadOnlyCollection<Guid> classIds, CancellationToken cancellationToken) =>
        await db.ConceptLessons.AsNoTracking()
            .Where(l => l.PublishedUtc != null && db.ConceptLessonClasses.Any(c => c.LessonId == l.Id && classIds.Contains(c.ClassId)))
            .OrderByDescending(l => l.PublishedUtc).ToListAsync(cancellationToken);

    public Task<ConceptLesson?> FindConceptLessonAsync(Guid lessonId, CancellationToken cancellationToken) =>
        db.ConceptLessons.SingleOrDefaultAsync(l => l.Id == lessonId, cancellationToken);

    public async Task<IReadOnlyList<ConceptLessonClass>> GetConceptLessonClassesAsync(IReadOnlyCollection<Guid> lessonIds, CancellationToken cancellationToken) =>
        await db.ConceptLessonClasses.Where(c => lessonIds.Contains(c.LessonId)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ConceptLessonCheck>> GetConceptChecksAsync(Guid studentId, IReadOnlyCollection<Guid> lessonIds, CancellationToken cancellationToken) =>
        await db.ConceptLessonChecks.AsNoTracking().Where(c => c.StudentId == studentId && lessonIds.Contains(c.LessonId)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, int>> CountConceptChecksAsync(IReadOnlyCollection<Guid> lessonIds, CancellationToken cancellationToken) =>
        await db.ConceptLessonChecks.AsNoTracking().Where(c => lessonIds.Contains(c.LessonId))
            .GroupBy(c => c.LessonId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

    public void Add(object entity) => db.Add(entity);

    public void Remove(object entity) => db.Remove(entity);

    public Task SaveAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
