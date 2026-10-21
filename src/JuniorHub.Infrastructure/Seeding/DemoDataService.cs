using JuniorHub.Domain.Enums;
using System.Reflection;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Options;

namespace JuniorHub.Infrastructure.Seeding;

internal sealed class DemoDataService(
    JuniorHubDbContext db,
    IPasswordHasher passwordHasher,
    TimeProvider clock,
    IOptions<XpOptions> xpOptions,
    IOptions<SeedOptions> seedOptions) : IDemoDataService
{
    private static readonly MethodInfo DeleteAllMethod =
        typeof(DemoDataService).GetMethod(nameof(DeleteAllAsync), BindingFlags.NonPublic | BindingFlags.Instance)!;

    public async Task<bool> SeedAsync(CancellationToken cancellationToken = default)
    {
        await db.Database.MigrateAsync(cancellationToken);
        if (await db.Schools.AnyAsync(cancellationToken))
        {
            await AddNewMentorsAsync(cancellationToken);
            await AssignMissingMentorsAsync(cancellationToken);
            await AddNewJobsAsync(cancellationToken);
            await SyncLearningContentAsync(cancellationToken);
            await FillDemoAvatarsAsync(cancellationToken);
            await FillDemoHistoryAsync(cancellationToken);
            return false;
        }

        await LoadAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// Demo students loaded before they had a gender and an avatar get the ones from school.json (21 Oct 2026).
    /// Only empty values are filled, so an avatar a student picked stays.
    /// </summary>
    internal async Task FillDemoAvatarsAsync(CancellationToken cancellationToken)
    {
        // Only the students are used; the users the builder makes are never saved, so their hash is a placeholder.
        var seeded = DemoSeedBuilder.Build(SeedContent.Load(), xpOptions.Value, passwordHash: "not-saved", clock.GetUtcNow().UtcDateTime)
            .Students.Where(s => s.Gender is not null).ToDictionary(s => s.Id);
        var ids = seeded.Keys.ToList();
        var students = await db.Students.Where(s => ids.Contains(s.Id) && (s.Gender == null || s.PhotoUrl == null)).ToListAsync(cancellationToken);
        if (students.Count == 0) return;

        foreach (var student in students)
        {
            var seed = seeded[student.Id];
            if (student.Gender is null) student.SetGender(seed.Gender!.Value);
            if (student.PhotoUrl is null && student.Gender == seed.Gender) student.PhotoUrl = seed.PhotoUrl;
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// The demo history added to the seed on 21 Oct 2026 (completed projects with their review and links, links of the running
    /// squads, mentor sessions and practice interviews with certificates), added to a database loaded before. Only rows of
    /// demo students are added, and only where the student has nothing of that kind yet, so what people did live stays.
    /// </summary>
    internal async Task FillDemoHistoryAsync(CancellationToken cancellationToken)
    {
        var seed = DemoSeedBuilder.Build(SeedContent.Load(), xpOptions.Value, passwordHash: "not-saved", clock.GetUtcNow().UtcDateTime);
        var seededStudents = seed.Students.Select(s => s.Id).ToList();
        var students = await db.Students.Where(s => seededStudents.Contains(s.Id)).ToDictionaryAsync(s => s.Id, cancellationToken);
        var mentors = (await db.Mentors.Select(m => m.Id).ToListAsync(cancellationToken)).ToHashSet();

        // Completed projects that are new in squads.json, with their members, sprint and tasks.
        var squads = (await db.Squads.Select(q => q.Id).ToListAsync(cancellationToken)).ToHashSet();
        foreach (var squad in seed.Squads.Where(q => q.ProjectStatus == ProjectStatus.Completed && !squads.Contains(q.Id)))
        {
            var members = seed.SquadMembers.Where(m => m.SquadId == squad.Id).ToList();
            if (!members.All(m => students.ContainsKey(m.StudentId))) continue;
            if (squad.MonitorId is { } monitor && !mentors.Contains(monitor)) squad.MonitorId = null;
            var sprints = seed.Sprints.Where(x => x.SquadId == squad.Id).ToList();
            db.Squads.Add(squad);
            db.SquadMembers.AddRange(members);
            db.Sprints.AddRange(sprints);
            db.SquadTasks.AddRange(seed.SquadTasks.Where(t => sprints.Any(x => x.Id == t.SprintId)));
            squads.Add(squad.Id);
        }

        // Reviews of completed projects that have none.
        var reviewed = (await db.SquadReviews.Select(r => r.SquadId).ToListAsync(cancellationToken)).ToHashSet();
        db.SquadReviews.AddRange(seed.SquadReviews.Where(r => squads.Contains(r.SquadId) && !reviewed.Contains(r.SquadId) && mentors.Contains(r.MentorId)));

        // Links of a member who is still in that squad and has shared none there.
        var memberships = (await db.SquadMembers.Select(m => new { m.SquadId, m.StudentId }).ToListAsync(cancellationToken))
            .Select(m => (m.SquadId, m.StudentId)).ToHashSet();
        foreach (var m in db.ChangeTracker.Entries<Domain.Interns.SquadMember>().Select(e => e.Entity)) memberships.Add((m.SquadId, m.StudentId));
        var shared = (await db.SquadWorkLinks.Select(l => new { l.SquadId, l.StudentId }).ToListAsync(cancellationToken))
            .Select(l => (l.SquadId, l.StudentId)).ToHashSet();
        db.SquadWorkLinks.AddRange(seed.SquadWorkLinks.Where(l => memberships.Contains((l.SquadId, l.StudentId)) && !shared.Contains((l.SquadId, l.StudentId))));

        // Sessions of a student with no session yet, with the mentor they still have, at a time nobody took alone.
        var withSessions = (await db.MentorSessions.Select(x => x.StudentId).Distinct().ToListAsync(cancellationToken)).ToHashSet();
        var assigned = (await db.MentorAssignments.Where(a => a.EndedUtc == null).Select(a => new { a.StudentId, a.MentorId }).ToListAsync(cancellationToken))
            .Select(a => (a.StudentId, a.MentorId)).ToHashSet();
        var oneToOne = (await db.MentorSessions.Where(x => x.CancelledUtc == null && x.Type == MentorSessionType.OneToOne)
            .Select(x => new { x.MentorId, x.StartsUtc }).ToListAsync(cancellationToken)).Select(x => (x.MentorId, x.StartsUtc)).ToHashSet();
        db.MentorSessions.AddRange(seed.MentorSessions.Where(x => !withSessions.Contains(x.StudentId)
            && assigned.Contains((x.StudentId, x.MentorId)) && !oneToOne.Contains((x.MentorId, x.StartsUtc))));

        // Practice interviews of a student who has not applied to that job, with the XP once.
        var applied = (await db.JobApplications.Select(a => new { a.StudentId, a.JobPostingId }).ToListAsync(cancellationToken))
            .Select(a => (a.StudentId, a.JobPostingId)).ToHashSet();
        var xp = (await db.XpTransactions.Where(x => x.Reason == XpReason.SimulationCompleted).Select(x => new { x.StudentId, x.SourceId }).ToListAsync(cancellationToken))
            .Select(x => (x.StudentId, x.SourceId)).ToHashSet();
        var codes = (await db.SimulationCertificates.Select(c => c.CertificateCode).ToListAsync(cancellationToken)).ToHashSet();
        foreach (var application in seed.JobApplications)
        {
            if (!students.TryGetValue(application.StudentId, out var student) || applied.Contains((application.StudentId, application.JobPostingId))) continue;
            var certificates = application.Attempts.Where(t => t.Certificate is not null).Select(t => t.Certificate!).ToList();
            if (certificates.Any(c => codes.Contains(c.CertificateCode))) continue;
            db.JobApplications.Add(application);
            db.SimulationAttempts.AddRange(application.Attempts);
            db.SimulationCertificates.AddRange(certificates);
            if (!xp.Contains((student.Id, application.JobPostingId)))
                db.XpTransactions.Add(student.AwardXp(XpReason.SimulationCompleted, application.JobPostingId, xpOptions.Value.SimulationCompleted,
                    application.Attempts[^1].CompletedUtc));
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Courses, lessons and their questions from learning.json on a database that already has data (decision of
    /// 21 Oct 2026): new ones are added and existing ones get the new text and order, by their stable seed ids.
    /// Nothing is deleted, so student progress stays; school links are only added by a full seed or reset.
    /// </summary>
    internal async Task SyncLearningContentAsync(CancellationToken cancellationToken)
    {
        // Only the learning rows are used; the users the builder makes are never saved, so their hash is a placeholder.
        var seed = DemoSeedBuilder.Build(SeedContent.Load(), xpOptions.Value, passwordHash: "not-saved", clock.GetUtcNow().UtcDateTime);

        var modules = await db.Modules.ToDictionaryAsync(m => m.Id, cancellationToken);
        foreach (var m in seed.Modules)
        {
            if (!modules.TryGetValue(m.Id, out var existing)) { db.Modules.Add(m); continue; }
            existing.TrackId = m.TrackId;
            existing.Title = m.Title;
            existing.Summary = m.Summary;
            existing.IconKey = m.IconKey;
            existing.SortOrder = m.SortOrder;
        }

        var lessons = await db.Lessons.ToDictionaryAsync(l => l.Id, cancellationToken);
        foreach (var l in seed.Lessons)
        {
            if (!lessons.TryGetValue(l.Id, out var existing)) { db.Lessons.Add(l); continue; }
            existing.ModuleId = l.ModuleId;
            existing.Title = l.Title;
            existing.Concept = l.Concept;
            existing.Level = l.Level;
            existing.VideoUrl = l.VideoUrl;
            existing.DurationSeconds = l.DurationSeconds;
            existing.TryItStarterCode = l.TryItStarterCode;
            existing.TryItExpectedOutput = l.TryItExpectedOutput;
            existing.SortOrder = l.SortOrder;
        }

        var questions = await db.LessonQuestions.ToDictionaryAsync(q => q.Id, cancellationToken);
        foreach (var q in seed.LessonQuestions)
        {
            if (!questions.TryGetValue(q.Id, out var existing)) { db.LessonQuestions.Add(q); continue; }
            existing.Prompt = q.Prompt;
            existing.Options = q.Options;
            existing.CorrectOptionIndex = q.CorrectOptionIndex;
            existing.HelpIfWrong = q.HelpIfWrong;
            existing.SortOrder = q.SortOrder;
        }

        // A track has lessons once it has a course.
        var withCourses = seed.Modules.Select(m => m.TrackId).ToHashSet();
        foreach (var track in await db.Tracks.ToListAsync(cancellationToken)) track.HasLessons = withCourses.Contains(track.Id);

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Mentors added to mentors.json after the database was loaded (for example the Testing and Gaming mentors of
    /// 21 Oct 2026) are added without touching anything else.
    /// </summary>
    private async Task AddNewMentorsAsync(CancellationToken cancellationToken)
    {
        var existing = await db.Mentors.Select(m => m.Id).ToListAsync(cancellationToken);
        var tracks = await db.Tracks.ToDictionaryAsync(t => t.Code, t => t.Id, cancellationToken);
        var missing = SeedContent.Read<MentorsFile>("mentors.json").Mentors
            .Where(m => !existing.Contains(SeedIds.For("mentor", m.Key)) && tracks.ContainsKey(m.TrackCode))
            .Select(m => new Domain.Mentorship.Mentor
            {
                Id = SeedIds.For("mentor", m.Key),
                FullName = m.FullName,
                Title = m.Title,
                TrackId = tracks[m.TrackCode],
                PhotoUrl = m.PhotoUrl,
                YearsOfExperience = m.YearsOfExperience,
                Rating = m.Rating,
                Languages = m.Languages,
                Availability = m.Availability,
                Bio = m.Bio,
                Skills = m.Skills,
                IsActive = true,
            })
            .ToList();
        db.Mentors.AddRange(missing);

        // Mentor accounts (21 Oct 2026) for mentors who have none yet, with the demo password.
        var password = seedOptions.Value.StudentPassword;
        if (!string.IsNullOrWhiteSpace(password))
        {
            var withAccount = await db.Users.Where(u => u.Role == UserRole.Mentor).Select(u => u.Id).ToListAsync(cancellationToken);
            var hash = passwordHasher.Hash(password);
            var now = clock.GetUtcNow().UtcDateTime;
            db.Users.AddRange(SeedContent.Read<MentorsFile>("mentors.json").Mentors
                .Where(m => !withAccount.Contains(SeedIds.For("mentor", m.Key)))
                .Select(m => Domain.People.User.CreateMentor(SeedIds.For("mentor", m.Key), DemoSeedBuilder.MentorEmail(m.Key), hash, m.FullName, now)));
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// A student learning a track with no mentor in it (they chose it before mentors were per track) gets the track's
    /// mentor with the fewest students, then the best rated, as choosing a track does now.
    /// </summary>
    internal async Task AssignMissingMentorsAsync(CancellationToken cancellationToken)
    {
        var missing = await db.StudentTracks
            .Where(t => t.Status == StudentTrackStatus.Active)
            .Where(t => !db.MentorAssignments.Any(a => a.StudentId == t.StudentId && a.TrackId == t.TrackId && a.EndedUtc == null))
            .Select(t => new { t.StudentId, t.TrackId })
            .ToListAsync(cancellationToken);
        if (missing.Count == 0) return;

        var mentors = await db.Mentors.Where(m => m.IsActive)
            .Select(m => new { m.Id, m.TrackId, m.Rating, m.FullName, Load = db.MentorAssignments.Count(a => a.MentorId == m.Id && a.EndedUtc == null) })
            .ToListAsync(cancellationToken);
        var load = mentors.ToDictionary(m => m.Id, m => m.Load);
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var gap in missing)
        {
            var best = mentors.Where(m => m.TrackId == gap.TrackId)
                .OrderBy(m => load[m.Id]).ThenByDescending(m => m.Rating).ThenBy(m => m.FullName).FirstOrDefault();
            if (best is null) continue;
            db.MentorAssignments.Add(new Domain.Mentorship.MentorAssignment(gap.StudentId, best.Id, gap.TrackId, now));
            load[best.Id]++;
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Practice jobs added to jobs.json after the database was loaded (the Backend, Mobile, AI and Gaming jobs of
    /// 21 Oct 2026) are added with their questions, without touching anything else.
    /// </summary>
    internal async Task AddNewJobsAsync(CancellationToken cancellationToken)
    {
        var content = SeedContent.Read<JobsFile>("jobs.json");
        var existing = await db.JobPostings.Select(j => j.Id).ToListAsync(cancellationToken);
        var tracks = await db.Tracks.ToDictionaryAsync(t => t.Code, t => t.Id, cancellationToken);
        foreach (var (j, index) in content.Jobs.Select((j, i) => (j, i)))
        {
            if (existing.Contains(SeedIds.For("job", j.Key)) || !tracks.TryGetValue(j.TrackCode, out var trackId)) continue;
            var (job, questions) = DemoSeedBuilder.BuildJob(content, j, index + 1, trackId);
            db.JobPostings.Add(job);
            db.RecruitmentQuestions.AddRange(questions);
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ResetAsync(CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Rows that point to others go first, so no foreign key is broken along the way.
        foreach (var entityType in DeletionOrder(db.Model))
            await (Task)DeleteAllMethod.MakeGenericMethod(entityType.ClrType).Invoke(this, [cancellationToken])!;

        db.ChangeTracker.Clear();
        await LoadAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var password = seedOptions.Value.StudentPassword;
        if (string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException(
                $"{SeedOptions.SectionName}:{nameof(SeedOptions.StudentPassword)} is not set. Set Seed__StudentPassword or use dotnet user-secrets.");

        // One hash for every student: they share the demo password, and hashing 24 times would slow the reset.
        var now = clock.GetUtcNow().UtcDateTime;
        var seed = DemoSeedBuilder.Build(SeedContent.Load(), xpOptions.Value, passwordHasher.Hash(password), now);
        SeedAccounts.Add(seed, seedOptions.Value.Accounts, passwordHasher.Hash, xpOptions.Value, now);

        db.AddRange(seed.All());
        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();
    }

    private Task<int> DeleteAllAsync<TEntity>(CancellationToken cancellationToken) where TEntity : class =>
        db.Set<TEntity>().ExecuteDeleteAsync(cancellationToken);

    /// <summary>Entity types ordered so that every dependent comes before the principals it references.</summary>
    internal static IReadOnlyList<IEntityType> DeletionOrder(IModel model)
    {
        var remaining = model.GetEntityTypes().ToList();
        var ordered = new List<IEntityType>();

        while (remaining.Count > 0)
        {
            // An entity can be deleted once no remaining entity still references it.
            var next = remaining.FirstOrDefault(candidate => !remaining.Any(other =>
                other != candidate && other.GetForeignKeys().Any(fk => fk.PrincipalEntityType == candidate)))
                ?? throw new InvalidOperationException("The model has a foreign key cycle; reset cannot order the deletes.");

            ordered.Add(next);
            remaining.Remove(next);
        }

        return ordered;
    }
}
