using JuniorHub.Application.Hub;
using JuniorHub.Domain.Enums;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Tests.Infrastructure;

/// <summary>
/// The hub's queries one by one as SQL Server SQL (ToQueryString needs no server). GetAsync stops at its first query
/// without a server, so the later ones are checked here.
/// </summary>
public sealed class HubSqlTranslationTests
{
    private static JuniorHubDbContext Db() => new(new DbContextOptionsBuilder<JuniorHubDbContext>()
        .UseSqlServer("Server=127.0.0.1,1;Database=none;User Id=none;Password=none;TrustServerCertificate=True").Options);

    [Fact]
    public void The_last_simulation_translates()
    {
        using var db = Db();
        var studentId = Guid.NewGuid();
        var sql = db.JobApplications.AsNoTracking()
            .Where(a => a.StudentId == studentId)
            .SelectMany(a => a.Attempts, (a, attempt) => new { a.JobPosting.Role, a.JobPosting.CompanyName, attempt.ScorePercent, attempt.Passed, attempt.CompletedUtc })
            .OrderByDescending(s => s.CompletedUtc)
            .Select(s => new SimulationFacts(s.Role, s.CompanyName, s.ScorePercent, s.Passed, s.CompletedUtc))
            .ToQueryString();
        Assert.Contains("ORDER BY", sql);
    }

    [Fact]
    public void The_lessons_with_their_school_link_translate()
    {
        using var db = Db();
        var trackId = Guid.NewGuid();
        int? grade = null;
        var sql = db.Lessons.AsNoTracking()
            .Where(l => l.Module.TrackId == trackId)
            .OrderBy(l => l.Module.SortOrder).ThenBy(l => l.SortOrder)
            .Select(l => new { l.Id, l.Title, l.Level, Link = l.Links.Where(k => k.SchoolLesson.Grade == grade).Select(k => new { k.SchoolLesson.Subject, k.SchoolLesson.Title }).FirstOrDefault() })
            .ToQueryString();
        Assert.Contains("SELECT", sql);
    }

    [Fact]
    public void The_mentor_and_squad_translate()
    {
        using var db = Db();
        var studentId = Guid.NewGuid();
        Guid? focus = Guid.NewGuid();
        var mentor = db.MentorAssignments.AsNoTracking()
            .Where(a => a.StudentId == studentId && a.EndedUtc == null)
            .Where(a => db.StudentTracks.Any(t => t.StudentId == studentId && t.TrackId == a.TrackId && t.Status == StudentTrackStatus.Active))
            .OrderByDescending(a => a.TrackId == focus).ThenByDescending(a => a.StartedUtc)
            .Select(a => new MentorFacts(a.Mentor.Id, a.Mentor.FullName, a.Mentor.Title, a.Mentor.PhotoUrl))
            .ToQueryString();
        var squad = db.SquadMembers.AsNoTracking()
            .Where(m => m.StudentId == studentId && m.LeftUtc == null)
            .Select(m => new { m.Squad.Id, Sprint = m.Squad.Sprints.Where(s => s.Status == SprintStatus.Active)
                .Select(s => new { s.Name, Done = s.Tasks.Count(t => t.Status == SquadTaskStatus.Done), Total = s.Tasks.Count }).FirstOrDefault() })
            .ToQueryString();
        Assert.NotEmpty(mentor + squad);
    }
}
