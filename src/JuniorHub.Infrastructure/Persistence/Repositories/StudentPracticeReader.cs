using JuniorHub.Application.Teachers;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class StudentPracticeReader(JuniorHubDbContext db) : IStudentPracticeReader
{
    private const int SolvedScore = 70;

    public async Task<(int Lessons, int Problems)> CurriculumSizeAsync(IReadOnlyCollection<int> grades, CancellationToken cancellationToken)
    {
        var lessons = db.CurriculumLessons.AsNoTracking()
            .Where(l => db.CurriculumUnits.Any(u => u.Id == l.UnitId && grades.Contains(u.Grade)));
        var lessonCount = await lessons.CountAsync(cancellationToken);
        var problemCount = await db.CurriculumProblems.AsNoTracking().CountAsync(p => lessons.Any(l => l.Id == p.LessonId), cancellationToken);
        return (lessonCount, problemCount);
    }

    public async Task<IReadOnlyDictionary<Guid, StudentPracticeRow>> GetAsync(IReadOnlyCollection<Guid> studentIds, CancellationToken cancellationToken)
    {
        if (studentIds.Count == 0) return new Dictionary<Guid, StudentPracticeRow>();
        var attempts = await db.StudentProblemAttempts.AsNoTracking()
            .Where(a => studentIds.Contains(a.StudentId))
            .Select(a => new { a.StudentId, a.ProblemId, a.Score, a.TimeSeconds })
            .ToListAsync(cancellationToken);
        var problemLessons = await db.CurriculumProblems.AsNoTracking()
            .Select(p => new { p.Id, p.LessonId }).ToListAsync(cancellationToken);
        var lessonOf = problemLessons.ToDictionary(p => p.Id, p => p.LessonId);
        var perLesson = problemLessons.GroupBy(p => p.LessonId).ToDictionary(g => g.Key, g => g.Count());

        return attempts.GroupBy(a => a.StudentId).ToDictionary(g => g.Key, g =>
        {
            var solved = g.GroupBy(a => a.ProblemId).Where(p => p.Max(a => a.Score) >= SolvedScore).Select(p => p.Key).ToList();
            var lessonsDone = solved.Where(lessonOf.ContainsKey).GroupBy(id => lessonOf[id])
                .Count(l => l.Count() >= perLesson.GetValueOrDefault(l.Key));
            return new StudentPracticeRow(lessonsDone, solved.Count, g.Sum(a => a.TimeSeconds));
        });
    }
}
