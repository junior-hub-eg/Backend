using JuniorHub.Application.Common;
using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace JuniorHub.Tests.Infrastructure;

/// <summary>
/// Checks the demo seed against JH-DCS §9 and against the database model, without a database:
/// every foreign key points to a seeded row, every unique index holds and every text fits its column.
/// </summary>
public sealed class DemoSeedTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 10, 17, 9, 0, 0, DateTimeKind.Utc);

    private readonly JuniorHubDbContext _db = new(
        new DbContextOptionsBuilder<JuniorHubDbContext>().UseSqlServer("Server=unused;Database=unused").Options);

    private readonly DemoSeed _seed = DemoSeedBuilder.Build(SeedContent.Load(), new XpOptions(), "hash", Now);

    public void Dispose() => _db.Dispose();

    [Fact]
    public void Seed_matches_the_content_list_of_the_data_schema()
    {
        Assert.Single(_seed.Schools);
        // 60 students (with the Code Crafters and the 9C/9D students of 26 Oct 2026) and the mentors' accounts.
        Assert.Equal(60, _seed.Users.Count(u => u.IsActive && u.Role == UserRole.Student));
        Assert.Equal(_seed.Mentors.Count, _seed.Users.Count(u => u.Role == UserRole.Mentor));
        Assert.Equal(63, _seed.Students.Count);
        Assert.Equal(3, _seed.ActivationInvites.Count);
        Assert.Equal(_seed.Students.Count, _seed.Parents.Count);
        Assert.Equal(8, _seed.Tracks.Count);
        Assert.All(_seed.Tracks, t => Assert.InRange(_seed.TrackVideos.Count(v => v.TrackId == t.Id), 1, 2));
        Assert.Equal(24, _seed.TrackQuizQuestions.Count);
        // Every track has courses with 3 levels (decision of 21 Oct 2026); the 4 JavaScript lessons link to school.
        Assert.Equal(38, _seed.Modules.Count);
        Assert.Equal(115, _seed.Lessons.Count);
        Assert.Equal(4, _seed.LessonLinks.Count);
        Assert.Equal(3, _seed.SchoolLessons.Count(l => l.Subject == SchoolSubject.Math));
        Assert.Equal(1, _seed.SchoolLessons.Count(l => l.Subject == SchoolSubject.Science));
        Assert.All(_seed.SchoolLessons, l => Assert.Equal(9, l.Grade));
        // Every track has two mentors to choose from since 21 Oct 2026.
        Assert.Equal(16, _seed.Mentors.Count);
        Assert.All(_seed.Tracks, t => Assert.True(_seed.Mentors.Count(m => m.TrackId == t.Id) >= 2));
        Assert.True(_seed.Mentors.Count(m => m.TrackId == TrackId("FRONTEND")) >= 2);
        // 13 squads working now (Code Crafters still needs a Frontend member; two wait for their monitor's review since
        // 26 Oct 2026), and 5 completed projects for My Projects.
        Assert.Equal(13, _seed.Squads.Count(s => s.ProjectStatus != ProjectStatus.Completed));
        Assert.Equal(2, _seed.Squads.Count(s => s.ProjectStatus == ProjectStatus.InReview));
        Assert.Equal(5, _seed.Squads.Count(s => s.ProjectStatus == ProjectStatus.Completed));
        Assert.All(_seed.Sprints, s => Assert.Equal(8, _seed.SquadTasks.Count(t => t.SprintId == s.Id)));
        Assert.Equal(8, _seed.JobPostings.Count);
        Assert.Equal(_seed.Tracks.Select(t => t.Id).Order(), _seed.JobPostings.Select(j => j.TrackId).Distinct().Order());
        Assert.Contains(_seed.JobPostings, j => j.TrackId == TrackId("FRONTEND"));
        Assert.All(_seed.JobPostings, j => Assert.Equal(5, _seed.RecruitmentQuestions.Count(q => q.JobPostingId == j.Id)));
        Assert.InRange(_seed.ActivityEvents.Count, 10, 15);
    }

    [Fact]
    public void Every_page_has_history_projects_sessions_and_certificates()
    {
        // Completed projects: approved by their monitor, with every member's links.
        foreach (var squad in _seed.Squads.Where(s => s.ProjectStatus == ProjectStatus.Completed))
        {
            var review = Assert.Single(_seed.SquadReviews, r => r.SquadId == squad.Id);
            Assert.Equal(squad.MonitorId, review.MentorId);
            Assert.Equal(ReviewDecision.Approved, review.Decision);
            Assert.All(_seed.SquadMembers.Where(m => m.SquadId == squad.Id),
                m => Assert.Contains(_seed.SquadWorkLinks, l => l.SquadId == squad.Id && l.StudentId == m.StudentId));
        }
        Assert.All(_seed.SquadWorkLinks, l => Assert.True(SquadWorkLink.IsValid(l.Kind, l.Url), l.Url));
        // The demo student pastes their own links during the demo.
        Assert.DoesNotContain(_seed.SquadWorkLinks, l => l.StudentId == _seed.DemoStudentId && l.SquadId == _seed.DemoSquadId);

        // Sessions with the student's own mentor, at the mentor's times: some done, some coming.
        Assert.Contains(_seed.MentorSessions, s => s.StartsUtc < Now);
        Assert.Contains(_seed.MentorSessions, s => s.StartsUtc > Now);
        Assert.All(_seed.MentorSessions, s => Assert.Contains(_seed.MentorAssignments, a => a.StudentId == s.StudentId && a.MentorId == s.MentorId));

        // Practice interviews of the student's track, each passed once with a certificate and XP once.
        Assert.NotEmpty(_seed.JobApplications);
        Assert.All(_seed.JobApplications, a =>
        {
            Assert.Equal(ApplicationStatus.InterviewPassed, a.Status);
            Assert.Matches("^JH-SIM-[A-Z0-9]{6}$", Assert.Single(a.Attempts, t => t.Certificate is not null).Certificate!.CertificateCode);
            Assert.Single(_seed.XpTransactions, x => x.StudentId == a.StudentId && x.Reason == XpReason.SimulationCompleted && x.SourceId == a.JobPostingId);
        });
        Assert.Contains(_seed.JobApplications, a => a.Attempts.Count == 2 && !a.Attempts[0].Passed);
        Assert.Equal(_seed.JobApplications.Count, _seed.JobApplications.Select(a => a.Attempts.Last().Certificate!.CertificateCode).Distinct().Count());
    }

    [Fact]
    public void Every_track_has_courses_with_three_levels_and_school_linked_javascript()
    {
        Assert.All(_seed.Tracks, t => Assert.True(t.HasLessons, t.Code));
        Assert.All(_seed.Modules, m => Assert.Equal(
            [TrackLevel.Beginner, TrackLevel.Intermediate, TrackLevel.Advanced],
            _seed.Lessons.Where(l => l.ModuleId == m.Id).Select(l => l.Level).Distinct().Order()));
        Assert.All(_seed.Lessons, l => Assert.InRange(_seed.LessonQuestions.Count(q => q.LessonId == l.Id), 2, 4));

        // The lessons linked to school each have a school question in their quiz.
        Assert.All(_seed.LessonLinks, link =>
            Assert.Contains(_seed.LessonQuestions, q => q.LessonId == link.LessonId && q.IsSchoolLinked));
    }

    [Fact]
    public void Every_correct_answer_points_to_an_existing_option()
    {
        Assert.All(_seed.TrackQuizQuestions, q => Assert.InRange(q.CorrectOptionIndex, 0, q.Options.Count - 1));
        Assert.All(_seed.LessonQuestions, q => Assert.InRange(q.CorrectOptionIndex, 0, q.Options.Count - 1));
        Assert.All(_seed.RecruitmentQuestions, q => Assert.InRange(q.CorrectOptionIndex, 0, q.Options.Count - 1));
        Assert.All(_seed.TrackQuizQuestions, q => Assert.InRange(q.Options.Count, 2, 4));
    }

    [Fact]
    public void Students_waiting_for_activation_have_no_password_and_no_activity()
    {
        foreach (var invite in _seed.ActivationInvites)
        {
            var user = _seed.Users.Single(u => u.Id == invite.StudentId);
            Assert.Equal(UserStatus.PendingActivation, user.Status);
            Assert.Null(user.PasswordHash);
            Assert.True(invite.ExpiresUtc > Now);
            Assert.DoesNotContain(_seed.XpTransactions, x => x.StudentId == user.Id);
            Assert.DoesNotContain(_seed.SquadMembers, m => m.StudentId == user.Id);
        }
    }

    [Fact]
    public void The_demo_student_starts_without_a_track_or_mentor()
    {
        // BR-03: the demo starts with Track Discovery.
        var demo = _seed.Students.Single(s => s.Id == _seed.DemoStudentId);

        Assert.Null(demo.ActiveTrackId);
        Assert.DoesNotContain(_seed.StudentTracks, t => t.StudentId == demo.Id);
        Assert.DoesNotContain(_seed.DiscoveryInterviews, i => i.StudentId == demo.Id);
        Assert.DoesNotContain(_seed.MentorAssignments, m => m.StudentId == demo.Id);
        Assert.Equal("mohammed.yasser@juniorhub.demo", _seed.Users.Single(u => u.Id == demo.Id).Email);
    }

    [Fact]
    public void The_demo_squad_moves_up_one_place_when_the_demo_student_finishes_a_task()
    {
        Assert.Equal(62.5m, Progress(_seed.DemoSquadId));
        Assert.Equal(5, Rank(_seed.DemoSquadId));

        var task = _seed.SquadTasks.Single(t => t.AssigneeStudentId == _seed.DemoStudentId && t.Status == SquadTaskStatus.Review);
        task.MoveTo(SquadTaskStatus.Done, _seed.DemoStudentId, Now);

        Assert.Equal(75m, Progress(_seed.DemoSquadId));
        Assert.Equal(4, Rank(_seed.DemoSquadId));
    }

    [Fact]
    public void Total_xp_equals_the_sum_of_xp_transactions()
    {
        // DR-12
        Assert.All(_seed.Students, s =>
            Assert.Equal(s.TotalXp, _seed.XpTransactions.Where(x => x.StudentId == s.Id).Sum(x => x.Points)));
    }

    [Fact]
    public void Every_finished_lesson_and_task_has_its_xp_and_every_linked_lesson_its_badge()
    {
        foreach (var progress in _seed.LessonProgress.Where(p => p.IsDone))
        {
            Assert.Contains(_seed.XpTransactions, x => x.StudentId == progress.StudentId && x.Reason == XpReason.LessonPassed && x.SourceId == progress.LessonId);
            if (_seed.LessonLinks.SingleOrDefault(l => l.LessonId == progress.LessonId) is not { } link) continue;
            Assert.Contains(_seed.StudentBadges, b => b.StudentId == progress.StudentId && b.BadgeId == link.BadgeId);
        }

        // Past projects are history for My Projects and add no XP.
        var activeSprints = _seed.Sprints.Where(s => s.Status == SprintStatus.Active).Select(s => s.Id).ToHashSet();
        foreach (var task in _seed.SquadTasks.Where(t => t.Status == SquadTaskStatus.Done && activeSprints.Contains(t.SprintId)))
            Assert.Contains(_seed.XpTransactions, x => x.StudentId == task.AssigneeStudentId && x.Reason == XpReason.TaskDone && x.SourceId == task.Id);
    }

    [Fact]
    public void Nothing_happens_in_the_future_and_the_parent_view_has_activity()
    {
        Assert.All(_seed.ActivityEvents, e => Assert.True(e.CreatedUtc < Now));
        Assert.All(_seed.XpTransactions, x => Assert.True(x.CreatedUtc < Now));
        Assert.Contains(_seed.ActivityEvents, e => e.StudentId == _seed.DemoStudentId);
    }

    [Fact]
    public void Seed_ids_are_the_same_on_every_build()
    {
        var again = DemoSeedBuilder.Build(SeedContent.Load(), new XpOptions(), "hash", Now.AddDays(1));

        Assert.Equal(_seed.DemoStudentId, again.DemoStudentId);
        Assert.Equal(_seed.SchoolId, again.SchoolId);
        Assert.Equal(_seed.Tracks.Select(t => t.Id), again.Tracks.Select(t => t.Id));
        Assert.Equal(_seed.SquadTasks.Select(t => t.Id), again.SquadTasks.Select(t => t.Id));
    }

    [Fact]
    public void Every_foreign_key_points_to_a_seeded_row()
    {
        var idsByType = _seed.All().GroupBy(e => e.GetType()).ToDictionary(g => g.Key, g => g.Select(e => ((Entity)e).Id).ToHashSet());

        var broken = new List<string>();
        foreach (var row in _seed.All())
        {
            var entityType = _db.Model.FindEntityType(row.GetType())!;
            foreach (var fk in entityType.GetForeignKeys())
            {
                if (fk.Properties.Single().PropertyInfo!.GetValue(row) is not Guid value) continue;
                if (!idsByType.TryGetValue(fk.PrincipalEntityType.ClrType, out var ids) || !ids.Contains(value))
                    broken.Add($"{entityType.ClrType.Name}.{fk.Properties.Single().Name} -> {fk.PrincipalEntityType.ClrType.Name}");
            }
        }

        Assert.Empty(broken.Distinct());
    }

    [Fact]
    public void Every_unique_index_holds()
    {
        var broken = new List<string>();
        foreach (var group in _seed.All().GroupBy(e => e.GetType()))
        {
            var entityType = _db.Model.FindEntityType(group.Key)!;
            foreach (var index in entityType.GetIndexes().Where(i => i.IsUnique))
            {
                var keys = group.Where(row => MatchesFilter(index, row))
                    .Select(row => string.Join("|", index.Properties.Select(p => p.PropertyInfo!.GetValue(row))))
                    .ToList();
                if (keys.Count != keys.Distinct().Count())
                    broken.Add($"{group.Key.Name}({string.Join(", ", index.Properties.Select(p => p.Name))})");
            }

            var ids = group.Select(e => ((Entity)e).Id).ToList();
            if (ids.Count != ids.Distinct().Count()) broken.Add($"{group.Key.Name}.Id");
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Every_text_fits_its_column_and_required_values_are_set()
    {
        var broken = new List<string>();
        foreach (var row in _seed.All())
        {
            foreach (var property in _db.Model.FindEntityType(row.GetType())!.GetProperties().Where(p => p.PropertyInfo is not null))
            {
                var value = property.PropertyInfo!.GetValue(row);
                if (value is null && !property.IsNullable) broken.Add($"{row.GetType().Name}.{property.Name} is required");
                if (value is string text && property.GetMaxLength() is { } max && text.Length > max)
                    broken.Add($"{row.GetType().Name}.{property.Name} is {text.Length} characters, max {max}");
            }
        }

        Assert.Empty(broken.Distinct());
    }

    [Fact]
    public void Reset_deletes_dependents_before_the_rows_they_reference()
    {
        var order = DemoDataService.DeletionOrder(_db.Model).ToList();

        Assert.Equal(_db.Model.GetEntityTypes().Count(), order.Count);
        foreach (var entityType in order)
            foreach (var fk in entityType.GetForeignKeys().Where(fk => fk.PrincipalEntityType != entityType))
                Assert.True(order.IndexOf(entityType) < order.IndexOf((IEntityType)fk.PrincipalEntityType),
                    $"{entityType.ClrType.Name} must be deleted before {fk.PrincipalEntityType.ClrType.Name}.");
    }

    private Guid TrackId(string code) => _seed.Tracks.Single(t => t.Code == code).Id;

    private decimal Progress(Guid squadId)
    {
        var sprint = _seed.Sprints.Single(s => s.SquadId == squadId && s.Status == SprintStatus.Active);
        var tasks = _seed.SquadTasks.Where(t => t.SprintId == sprint.Id).ToList();
        return Sprint.CalculateProgressPercent(tasks.Count(t => t.Status == SquadTaskStatus.Done), tasks.Count);
    }

    /// <summary>FR-INT-06: by progress, ties by name.</summary>
    private int Rank(Guid squadId) =>
        _seed.Squads.Where(s => _seed.Sprints.Any(p => p.SquadId == s.Id && p.Status == SprintStatus.Active))
            .OrderByDescending(s => Progress(s.Id)).ThenBy(s => s.Name, StringComparer.Ordinal)
            .Select(s => s.Id).ToList().IndexOf(squadId) + 1;

    /// <summary>Evaluates the filters used by this model's filtered unique indexes (DR-02, DR-03, DR-09).</summary>
    private static bool MatchesFilter(IIndex index, object row)
    {
        var filter = index.GetFilter();
        if (filter is null) return true;
        return filter switch
        {
            "[Status] = N'Active'" => row.GetType().GetProperty("Status")!.GetValue(row)!.ToString() == "Active",
            "[EndedUtc] IS NULL" => row.GetType().GetProperty("EndedUtc")!.GetValue(row) is null,
            "[LeftUtc] IS NULL" => row.GetType().GetProperty("LeftUtc")!.GetValue(row) is null,
            "[PortfolioSlug] IS NOT NULL" => row.GetType().GetProperty("PortfolioSlug")!.GetValue(row) is not null,
            _ => throw new InvalidOperationException($"Add the filter {filter} to {nameof(MatchesFilter)}."),
        };
    }
}
