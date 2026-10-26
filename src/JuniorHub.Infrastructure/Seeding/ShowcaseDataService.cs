using System.Security.Cryptography;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Mentorship;
using JuniorHub.Domain.People;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>
/// Showcase data for the live server (26 Oct 2026), so every page has something to show: the demo school with its students,
/// squads and history, the demo mentors' and teacher's workspaces, and a full workspace for the real mentors in
/// Showcase:MentorEmails. Only missing rows are added and nothing is deleted, so it can run at every start-up. The demo
/// students sign in with Seed:StudentPassword when it is set; without it nobody can sign in as them.
/// </summary>
public sealed class ShowcaseDataService(
    JuniorHubDbContext db,
    IPasswordHasher passwordHasher,
    TimeProvider clock,
    IOptions<XpOptions> xpOptions,
    IOptions<SeedOptions> seedOptions,
    IOptions<ShowcaseOptions> showcaseOptions,
    ILogger<ShowcaseDataService> logger)
{
    /// <summary>The weekly times given to a real mentor who has none yet (Cairo time).</summary>
    private static readonly (DayOfWeek Day, string Time)[] DefaultSlots =
        [(DayOfWeek.Sunday, "17:00"), (DayOfWeek.Tuesday, "18:00"), (DayOfWeek.Thursday, "18:00"), (DayOfWeek.Saturday, "12:00")];

    private const int StudentsPerMentor = 6;

    /// <summary>Each part is tried on its own: a failure (a table not created yet, say) is logged and the site still starts.</summary>
    public async Task FillAsync(CancellationToken cancellationToken = default)
    {
        await TryAsync("demo school", AddDemoSchoolAsync, cancellationToken);
        await TryAsync("extra schools", AddExtraSchoolsAsync, cancellationToken);
        await TryAsync("mentor area history", AddMentorAreaRowsAsync, cancellationToken);
        await TryAsync("demo mentors' workspace",
            c => new MentorWorkspaceSeed(db, clock, DemoMentorIds()).FillAsync(c), cancellationToken);
        await TryAsync("demo teacher", c => new TeacherWorkspaceSeed(db, clock).FillAsync(c), cancellationToken);
        await TryAsync("curriculum library", c => new CurriculumLibrarySeed(db, clock).FillAsync(c), cancellationToken);
        foreach (var email in showcaseOptions.Value.MentorEmails.Where(e => !string.IsNullOrWhiteSpace(e)))
            await TryAsync($"workspace of {email}", c => FillMentorAsync(email, c), cancellationToken);
        await TryAsync("platform activity", c => new PlatformActivitySeed(db, clock, showcaseOptions.Value.MentorEmails).FillAsync(c), cancellationToken);
        await TryAsync("demo certificates", c => new TrackCertificateSeed(db, clock,
            DemoSeedBuilder.Build(SeedContent.Load(), xpOptions.Value, "not-saved", clock.GetUtcNow().UtcDateTime).Students.Select(x => x.Id).ToList())
            .FillAsync(c), cancellationToken);
        // The seeds write the chats the one chat replaced; their messages are copied in (27 Oct 2026).
        await TryAsync("chat history", c => ChatHistoryImport.EnsureAsync(db, c), cancellationToken);
    }

    private async Task TryAsync(string part, Func<CancellationToken, Task> fill, CancellationToken cancellationToken)
    {
        try
        {
            await fill(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            db.ChangeTracker.Clear();
            logger.LogError(exception, "Showcase data: could not add the {Part}.", part);
        }
    }

    /// <summary>
    /// The whole demo seed, once: only while the demo school is missing. Rows that are already there (the catalog loaded by
    /// CatalogDataService, for example) are kept as they are.
    /// </summary>
    internal async Task AddDemoSchoolAsync(CancellationToken cancellationToken)
    {
        var content = SeedContent.Load();
        if (await db.Schools.AnyAsync(s => s.Id == SeedIds.For("school", content.School.School.Key), cancellationToken)) return;

        var seed = DemoSeedBuilder.Build(content, xpOptions.Value, StudentPasswordHash(), clock.GetUtcNow().UtcDateTime);
        await SaveNewRowsAsync(seed, cancellationToken);
        logger.LogInformation("Showcase data: the demo school and its students were added.");
    }

    /// <summary>
    /// The extra demo schools (<see cref="ExtraSchools"/>), each once: a school that is there already is skipped. The shared
    /// tracks, courses, mentors and jobs are kept as they are, and a 1:1 session at a time the mentor already has is left out.
    /// </summary>
    internal async Task AddExtraSchoolsAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var passwordHash = StudentPasswordHash();
        foreach (var (spec, content) in ExtraSchools.All(SeedContent.Load()))
        {
            if (await db.Schools.AnyAsync(s => s.Id == SeedIds.For("school", spec.Key), cancellationToken)) continue;
            var seed = DemoSeedBuilder.Build(content, xpOptions.Value, passwordHash, now);

            var mentors = seed.MentorSessions.Select(s => s.MentorId).Distinct().ToList();
            var booked = (await db.MentorSessions.Where(s => mentors.Contains(s.MentorId) && s.CancelledUtc == null)
                .Select(s => new { s.MentorId, s.StartsUtc }).ToListAsync(cancellationToken))
                .Select(s => (s.MentorId, s.StartsUtc)).ToHashSet();
            seed.MentorSessions.RemoveAll(s => s.Type == MentorSessionType.OneToOne && booked.Contains((s.MentorId, s.StartsUtc)));

            await SaveNewRowsAsync(seed, cancellationToken);
            logger.LogInformation("Showcase data: the school {School} and its {Count} students were added.", spec.Name, seed.Students.Count);
        }
    }

    /// <summary>Saves every row of the seed whose key is not in the database yet; rows that are there are kept as they are.</summary>
    private async Task SaveNewRowsAsync(DemoSeed seed, CancellationToken cancellationToken)
    {
        var rows = seed.All().ToList();
        var existing = new HashSet<(Type, string)>();
        foreach (var group in rows.GroupBy(r => r.GetType()))
            foreach (var key in await ExistingKeysAsync(group.Key, group.ToList(), cancellationToken))
                existing.Add((group.Key, key));

        db.AddRange(rows);
        foreach (var entry in db.ChangeTracker.Entries().Where(e => e.State == EntityState.Added).ToList())
            if (existing.Contains((entry.Metadata.ClrType, KeyOf(entry.Metadata.FindPrimaryKey()!, entry.Entity))))
                entry.State = EntityState.Unchanged;

        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();
    }

    /// <summary>
    /// The mentor area's demo rows (26 Oct 2026) for a demo school loaded before them: the squads' goals and tech stack, earlier
    /// sprints with their tasks, deliverables, student reviews, delays and group chats. Only rows of squads that are there
    /// and whose ids are missing are added.
    /// </summary>
    internal async Task AddMentorAreaRowsAsync(CancellationToken cancellationToken)
    {
        var seed = DemoSeedBuilder.Build(SeedContent.Load(), xpOptions.Value, "not-saved", clock.GetUtcNow().UtcDateTime);
        var ids = seed.Squads.Select(q => q.Id).ToList();
        var squads = await db.Squads.Where(q => ids.Contains(q.Id)).ToListAsync(cancellationToken);
        if (squads.Count == 0) return;
        var present = squads.Select(q => q.Id).ToHashSet();
        foreach (var squad in squads.Where(q => q.Goals == ""))
        {
            var seeded = seed.Squads.Single(q => q.Id == squad.Id);
            squad.Goals = seeded.Goals;
            squad.TechStack = seeded.TechStack;
        }

        var sprints = seed.Sprints.Where(s => present.Contains(s.SquadId) && s.Status == SprintStatus.Closed && s.Name.StartsWith("Sprint 0")).ToList();
        var sprintIds = sprints.Select(s => s.Id).ToHashSet();
        var rows = new List<object>();
        rows.AddRange(sprints);
        rows.AddRange(seed.SquadTasks.Where(t => sprintIds.Contains(t.SprintId)));
        rows.AddRange(seed.ProjectDeliverables.Where(d => present.Contains(d.SquadId)));
        rows.AddRange(seed.StudentReviews.Where(r => present.Contains(r.SquadId)));
        rows.AddRange(seed.SquadDelays.Where(d => present.Contains(d.SquadId)));
        rows.AddRange(seed.SquadChatMessages.Where(m => present.Contains(m.SquadId)));

        var students = (await db.Students.Select(x => x.Id).ToListAsync(cancellationToken)).ToHashSet();
        var mentors = (await db.Mentors.Select(x => x.Id).ToListAsync(cancellationToken)).ToHashSet();
        rows = rows.Where(r => r switch
        {
            Domain.Interns.StudentReview review => students.Contains(review.StudentId) && mentors.Contains(review.MentorId),
            Domain.Interns.SquadDelay delay => mentors.Contains(delay.MentorId),
            Domain.Interns.SquadTask task => task.AssigneeStudentId is not { } a || students.Contains(a),
            _ => true,
        }).ToList();

        var existing = new HashSet<(Type, string)>();
        foreach (var group in rows.GroupBy(r => r.GetType()))
            foreach (var key in await ExistingKeysAsync(group.Key, group.ToList(), cancellationToken))
                existing.Add((group.Key, key));
        var added = rows.Where(r => !existing.Contains((r.GetType(), KeyOf(db.Model.FindEntityType(r.GetType())!.FindPrimaryKey()!, r)))).ToList();
        db.AddRange(added);
        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();
        if (added.Count > 0) logger.LogInformation("Showcase data: {Count} mentor area rows were added.", added.Count);
    }

    /// <summary>
    /// A real mentor's workspace: up to six demo students of their track (moved from a demo mentor when needed), weekly times
    /// if they have none, past and coming sessions with notes and feedback, two conversations and squads to monitor, one of
    /// them waiting for review. Each part is added only while the mentor has none of it.
    /// </summary>
    internal async Task FillMentorAsync(string email, CancellationToken cancellationToken)
    {
        var normalized = User.NormalizeEmail(email);
        var userId = await db.Users.Where(u => u.Email == normalized && u.Role == UserRole.Mentor)
            .Select(u => (Guid?)u.Id).SingleOrDefaultAsync(cancellationToken);
        var mentor = userId is null ? null : await db.Mentors.SingleOrDefaultAsync(m => m.Id == userId, cancellationToken);
        if (mentor is null)
        {
            logger.LogInformation("Showcase data: no mentor account for {Email}.", email);
            return;
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var schoolId = SeedIds.For("school", SeedContent.Load().School.School.Key);
        var demoMentors = DemoMentorIds();

        if (!await db.MentorSlots.AnyAsync(s => s.MentorId == mentor.Id, cancellationToken))
            db.MentorSlots.AddRange(DefaultSlots.Select(s => new MentorSlot(mentor.Id, s.Day, s.Time)));

        var students = await AssignStudentsAsync(mentor, schoolId, demoMentors, now, cancellationToken);
        students = await BackdateDemoStudentsAsync(mentor.Id, students, now, cancellationToken);
        await AddSessionsAsync(mentor.Id, students, now, cancellationToken);
        await MonitorSquadsAsync(mentor.Id, schoolId, demoMentors, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        // Notes, feedback and conversations, without changing the mentor's own link, level or times.
        await new MentorWorkspaceSeed(db, clock, [mentor.Id], fillProfile: false).FillAsync(cancellationToken);
        db.ChangeTracker.Clear();
        logger.LogInformation("Showcase data: the workspace of {Email} is filled.", email);
    }

    /// <summary>The mentor's current students, after adding demo students of their track up to six.</summary>
    private async Task<List<(Guid StudentId, DateTime StartedUtc)>> AssignStudentsAsync(
        Mentor mentor, Guid schoolId, IReadOnlyCollection<Guid> demoMentors, DateTime now, CancellationToken cancellationToken)
    {
        var current = await db.MentorAssignments.Where(a => a.MentorId == mentor.Id && a.EndedUtc == null)
            .Select(a => new { a.StudentId, a.StartedUtc }).ToListAsync(cancellationToken);
        var result = current.Select(a => (a.StudentId, a.StartedUtc)).ToList();
        if (result.Count >= StudentsPerMentor) return result;

        // Demo students of the track whose mentor for it is a demo mentor (or who have none), those without one first.
        var learning = await db.StudentTracks.Where(t => t.TrackId == mentor.TrackId)
            .Join(db.Students.Where(s => s.SchoolId == schoolId), t => t.StudentId, s => s.Id, (t, s) => s.Id)
            .ToListAsync(cancellationToken);
        var open = await db.MentorAssignments.Where(a => a.TrackId == mentor.TrackId && a.EndedUtc == null)
            .ToListAsync(cancellationToken);
        var candidates = learning
            .Where(id => result.All(r => r.StudentId != id))
            .Select(id => (Id: id, Open: open.FirstOrDefault(a => a.StudentId == id)))
            .Where(s => s.Open is null || demoMentors.Contains(s.Open.MentorId))
            .OrderBy(s => s.Open is null ? 0 : 1).ThenBy(s => s.Id)
            .Take(StudentsPerMentor - result.Count).ToList();

        foreach (var (candidate, index) in candidates.Select((c, i) => (c, i)))
        {
            var started = now.AddDays(-30 + index);
            candidate.Open?.End(started);
            db.MentorAssignments.Add(new MentorAssignment(candidate.Id, mentor.Id, mentor.TrackId, started));
            result.Add((candidate.Id, started));
        }
        return result;
    }

    /// <summary>
    /// Demo students the mentor got in the last three weeks (by auto-assign, say) start a month ago instead, so they can have
    /// past sessions and feedback with the mentor. Only demo-school students are changed.
    /// </summary>
    private async Task<List<(Guid StudentId, DateTime StartedUtc)>> BackdateDemoStudentsAsync(
        Guid mentorId, List<(Guid StudentId, DateTime StartedUtc)> students, DateTime now, CancellationToken cancellationToken)
    {
        var schools = new[] { SeedContent.Load().School.School.Key }.Concat(ExtraSchools.Schools.Select(s => s.Key))
            .Select(k => SeedIds.For("school", k)).ToList();
        var recent = await db.MentorAssignments
            .Where(a => a.MentorId == mentorId && a.EndedUtc == null && a.StartedUtc > now.AddDays(-21)
                && db.Students.Any(s => s.Id == a.StudentId && s.SchoolId != null && schools.Contains(s.SchoolId.Value)))
            .OrderBy(a => a.StudentId).ToListAsync(cancellationToken);
        foreach (var (assignment, i) in recent.Select((a, i) => (a, i)))
            db.Entry(assignment).Property(a => a.StartedUtc).CurrentValue = now.AddDays(-30 + i % 7).AddHours(-i);
        var started = recent.ToDictionary(a => a.StudentId, a => a.StartedUtc);
        return students.Select(s => (s.StudentId, started.GetValueOrDefault(s.StudentId, s.StartedUtc))).ToList();
    }

    /// <summary>
    /// For each student without a session with this mentor: two past 1:1 sessions at the mentor's times (the first student
    /// missed the oldest one), and a coming session for every second student; the next free time is a group session.
    /// </summary>
    private async Task AddSessionsAsync(
        Guid mentorId, List<(Guid StudentId, DateTime StartedUtc)> students, DateTime now, CancellationToken cancellationToken)
    {
        var withSessions = (await db.MentorSessions.Where(s => s.MentorId == mentorId).Select(s => s.StudentId)
            .Distinct().ToListAsync(cancellationToken)).ToHashSet();
        var newcomers = students.Where(s => !withSessions.Contains(s.StudentId)).ToList();
        if (newcomers.Count == 0) return;

        var weekly = await db.MentorSlots.Where(s => s.MentorId == mentorId).ToListAsync(cancellationToken);
        var times = weekly.Count > 0
            ? weekly.Select(s => (Day: s.DayOfWeek, Time: TimeOnly.Parse(s.StartTime))).ToList()
            : DefaultSlots.Select(s => (Day: s.Day, Time: TimeOnly.Parse(s.Time))).ToList();
        var today = SchoolCalendar.Today(clock);
        var slots = Enumerable.Range(-35, 50).Select(today.AddDays)
            .SelectMany(day => times.Where(t => t.Day == day.DayOfWeek).Select(t => SchoolCalendar.ToUtc(day, t.Time)))
            .Order().ToList();
        var taken = (await db.MentorSessions.Where(s => s.MentorId == mentorId && s.CancelledUtc == null)
            .Select(s => s.StartsUtc).ToListAsync(cancellationToken)).ToHashSet();
        var past = slots.Where(s => s.AddMinutes(MentorSession.DurationMinutes) < now).Reverse().ToList();
        var coming = slots.Where(s => s > now.AddHours(2)).ToList();

        DateTime? Next(List<DateTime> pool, DateTime after)
        {
            var slot = pool.FirstOrDefault(s => s > after && !taken.Contains(s));
            if (slot == default) return null;
            taken.Add(slot);
            return slot;
        }

        foreach (var (student, index) in newcomers.Select((s, i) => (s, i)))
        {
            // The newest past times go to the first students; each student gets two different ones.
            for (var n = 0; n < 2; n++)
            {
                if (Next(past, student.StartedUtc) is not { } start) break;
                var session = new MentorSession(mentorId, student.StudentId, MentorSessionType.OneToOne, start, start.AddDays(-2));
                if (index == 0 && n == 1) session.MarkNoShow(start.AddHours(1));
                db.MentorSessions.Add(session);
            }
            if (index % 2 == 0 && Next(coming, now) is { } upcoming)
                db.MentorSessions.Add(new MentorSession(mentorId, student.StudentId, MentorSessionType.OneToOne, upcoming, now.AddHours(-index - 1)));
        }

        // A group session that two students booked.
        if (newcomers.Count >= 2 && Next(coming, now) is { } group)
            foreach (var student in newcomers.Take(2))
                db.MentorSessions.Add(new MentorSession(mentorId, student.StudentId, MentorSessionType.Group, group, now.AddHours(-5)));
    }

    /// <summary>A demo squad waiting for review and two working ones, taken from demo monitors, while the mentor monitors none.</summary>
    private async Task MonitorSquadsAsync(Guid mentorId, Guid schoolId, IReadOnlyCollection<Guid> demoMentors, CancellationToken cancellationToken)
    {
        if (await db.Squads.AnyAsync(q => q.MonitorId == mentorId, cancellationToken)) return;
        var squads = await db.Squads
            .Where(q => q.SchoolId == schoolId && q.ProjectStatus != ProjectStatus.Completed
                && (q.MonitorId == null || demoMentors.Contains(q.MonitorId.Value)))
            .OrderBy(q => q.Name).ToListAsync(cancellationToken);
        foreach (var squad in squads.Where(q => q.ProjectStatus == ProjectStatus.InReview).Take(1)
                     .Concat(squads.Where(q => q.ProjectStatus == ProjectStatus.InProgress).Take(2)))
            squad.MonitorId = mentorId;
    }

    private static IReadOnlyCollection<Guid> DemoMentorIds() =>
        SeedContent.Read<MentorsFile>("mentors.json").Mentors.Select(m => SeedIds.For("mentor", m.Key)).ToHashSet();

    /// <summary>The demo password when it is set; otherwise a random one nobody knows.</summary>
    private string StudentPasswordHash()
    {
        var password = seedOptions.Value.StudentPassword;
        return passwordHasher.Hash(string.IsNullOrWhiteSpace(password) ? Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) : password);
    }

    private async Task<IReadOnlyCollection<string>> ExistingKeysAsync(Type type, IReadOnlyList<object> rows, CancellationToken cancellationToken)
    {
        var key = db.Model.FindEntityType(type)?.FindPrimaryKey();
        if (key is null) return [];
        if (key.Properties is [{ ClrType: var clr } property] && clr == typeof(Guid))
        {
            var ids = rows.Select(r => (Guid)property.PropertyInfo!.GetValue(r)!).ToList();
            var method = typeof(ShowcaseDataService).GetMethod(nameof(ExistingIdsAsync), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .MakeGenericMethod(type);
            var found = new List<string>();
            foreach (var chunk in ids.Chunk(500))
                found.AddRange((await (Task<List<Guid>>)method.Invoke(this, [property.Name, chunk, cancellationToken])!).Select(g => g.ToString()));
            return found;
        }

        // Other keys are rare in the seed: look each row up and let it go again.
        var existing = new List<string>();
        foreach (var row in rows)
        {
            var values = key.Properties.Select(p => p.PropertyInfo!.GetValue(row)).ToArray();
            if (await db.FindAsync(type, values, cancellationToken) is not { } found) continue;
            db.Entry(found).State = EntityState.Detached;
            existing.Add(KeyOf(key, row));
        }
        return existing;
    }

    private async Task<List<Guid>> ExistingIdsAsync<T>(string keyName, Guid[] ids, CancellationToken cancellationToken) where T : class =>
        await db.Set<T>().Where(e => ids.Contains(EF.Property<Guid>(e, keyName))).Select(e => EF.Property<Guid>(e, keyName))
            .ToListAsync(cancellationToken);

    private static string KeyOf(IKey key, object row) =>
        string.Join("|", key.Properties.Select(p => p.PropertyInfo?.GetValue(row)?.ToString()));
}
