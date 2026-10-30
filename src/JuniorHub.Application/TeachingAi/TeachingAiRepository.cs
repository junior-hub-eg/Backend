using JuniorHub.Domain.People;
using JuniorHub.Domain.Teaching;

namespace JuniorHub.Application.TeachingAi;

/// <summary>Data of the video-to-subject links and the grammar coach (review notes of 25 Oct 2026).</summary>
public interface ITeachingAiRepository
{
    Task<IReadOnlyList<TrackVideoRow>> GetTrackVideosAsync(CancellationToken cancellationToken);
    Task<TrackVideoRow?> GetTrackVideoAsync(Guid videoId, CancellationToken cancellationToken);

    Task<IReadOnlyList<VideoSubjectLink>> GetLinksByTeacherAsync(Guid teacherId, CancellationToken cancellationToken);
    /// <summary>Links of the teachers of this school and grade, newest first.</summary>
    Task<IReadOnlyList<VideoSubjectLink>> GetLinksForAsync(Guid schoolId, int grade, CancellationToken cancellationToken);
    Task<VideoSubjectLink?> FindLinkAsync(Guid linkId, CancellationToken cancellationToken);
    Task<IReadOnlyList<VideoLinkCheck>> GetChecksAsync(Guid studentId, IReadOnlyCollection<Guid> linkIds, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<GrammarPassage>> GetPassagesByOwnerAsync(Guid ownerId, CancellationToken cancellationToken);
    Task<IReadOnlyList<GrammarPassage>> GetPublishedPassagesAsync(Guid schoolId, int grade, CancellationToken cancellationToken);
    Task<GrammarPassage?> FindPassageAsync(Guid passageId, CancellationToken cancellationToken);
    Task<IReadOnlyList<GrammarProgress>> GetProgressAsync(Guid studentId, CancellationToken cancellationToken);
    Task<GrammarProgress?> FindProgressAsync(Guid studentId, string topicKey, CancellationToken cancellationToken);
    Task<GrammarExercise?> FindExerciseAsync(Guid exerciseId, Guid studentId, CancellationToken cancellationToken);

    /// <summary>Tracked, to award XP.</summary>
    Task<Student?> FindStudentAsync(Guid studentId, CancellationToken cancellationToken);
    Task<bool> HasXpAsync(Guid studentId, Domain.Enums.XpReason reason, Guid sourceId, CancellationToken cancellationToken);

    /// <summary>Every grammar topic, untracked.</summary>
    Task<IReadOnlyList<GrammarTopicEntry>> GetTopicsAsync(CancellationToken cancellationToken);
    /// <summary>Tracked, to edit.</summary>
    Task<GrammarTopicEntry?> FindTopicAsync(Guid topicId, CancellationToken cancellationToken);
    /// <summary>Students per topic and status.</summary>
    Task<IReadOnlyDictionary<(string Key, string Status), int>> CountProgressByTopicAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<GrammarCorrection>> GetCorrectionsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, string>> GetPassageTitlesAsync(IReadOnlyCollection<Guid> passageIds, CancellationToken cancellationToken);

    /// <summary>The AI concept videos in their order; tracked, to keep the summaries the AI writes.</summary>
    Task<IReadOnlyList<ConceptVideo>> GetConceptVideosAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<ConceptLesson>> GetConceptLessonsByTeacherAsync(Guid teacherId, CancellationToken cancellationToken);
    /// <summary>Published lessons of these classes, newest first.</summary>
    Task<IReadOnlyList<ConceptLesson>> GetPublishedConceptLessonsAsync(IReadOnlyCollection<Guid> classIds, CancellationToken cancellationToken);
    /// <summary>Tracked, to publish or delete.</summary>
    Task<ConceptLesson?> FindConceptLessonAsync(Guid lessonId, CancellationToken cancellationToken);
    /// <summary>Tracked.</summary>
    Task<IReadOnlyList<ConceptLessonClass>> GetConceptLessonClassesAsync(IReadOnlyCollection<Guid> lessonIds, CancellationToken cancellationToken);
    Task<IReadOnlyList<ConceptLessonCheck>> GetConceptChecksAsync(Guid studentId, IReadOnlyCollection<Guid> lessonIds, CancellationToken cancellationToken);
    /// <summary>Students who answered each lesson's Quick Check.</summary>
    Task<IReadOnlyDictionary<Guid, int>> CountConceptChecksAsync(IReadOnlyCollection<Guid> lessonIds, CancellationToken cancellationToken);

    void Add(object entity);
    void Remove(object entity);
    /// <summary>Saves what was added (the default topics on a new database).</summary>
    Task SaveAsync(CancellationToken cancellationToken);
}

public sealed record TrackVideoRow(Guid Id, string TrackCode, string TrackName, string Title, string FileUrl, string? PosterUrl, int DurationSeconds);
