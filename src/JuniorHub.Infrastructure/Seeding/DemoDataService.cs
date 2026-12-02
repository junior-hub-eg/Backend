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
            await UpdateExistingAsync(cancellationToken);
            await EnsureAdminAsync(cancellationToken);
            await ChatHistoryImport.EnsureAsync(db, cancellationToken);
            return false;
        }

        await LoadAsync(cancellationToken);
        await ChatHistoryImport.EnsureAsync(db, cancellationToken);
        return true;
    }

    /// <summary>Adds the admin from Seed:Admin when it is set and there is no account with its email yet.</summary>
    public Task<bool> EnsureAdminAsync(CancellationToken cancellationToken = default) =>
        AdminAccount.EnsureAsync(db, seedOptions.Value.Admin, passwordHasher.Hash, clock.GetUtcNow().UtcDateTime, cancellationToken);

    /// <summary>On a database that already has data: what the seed gained since it was loaded, without deleting anything.</summary>
    internal async Task UpdateExistingAsync(CancellationToken cancellationToken)
    {
        await AddNewMentorsAsync(cancellationToken);
        await AssignMissingMentorsAsync(cancellationToken);
        await AddNewJobsAsync(cancellationToken);
        await SyncLearningContentAsync(cancellationToken);
        await SyncMentorPhotosAsync(cancellationToken);
        await AddNewDemoStudentsAsync(cancellationToken);
        await FillDemoAvatarsAsync(cancellationToken);
        await FillDemoHistoryAsync(cancellationToken);
        await PlaceTeamAccountsAsync(cancellationToken);
        await FixGendersAndAvatarsAsync(cancellationToken);
        await new MentorWorkspaceSeed(db, clock).FillAsync(cancellationToken);
        await new TeacherWorkspaceSeed(db, clock).FillAsync(cancellationToken);
        await new CurriculumLibrarySeed(db, clock).FillAsync(cancellationToken);
        await FillDemoCertificatesAsync(cancellationToken);
    }

    /// <summary>Demo track / capstone certificates while there are none yet (26 Oct 2026).</summary>
    internal async Task FillDemoCertificatesAsync(CancellationToken cancellationToken)
    {
        if (await db.TrackCertificates.AnyAsync(cancellationToken)) return;
        var demoStudents = DemoSeedBuilder.Build(SeedContent.Load(), xpOptions.Value, passwordHash: "not-saved", clock.GetUtcNow().UtcDateTime)
            .Students.Select(s => s.Id).ToList();
        await new TrackCertificateSeed(db, clock, demoStudents).FillAsync(cancellationToken);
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

        // Squads that are new in squads.json, running or completed, with their members, sprint and tasks.
        var squads = (await db.Squads.Select(q => q.Id).ToListAsync(cancellationToken)).ToHashSet();
        var inSquad = (await db.SquadMembers.Where(m => m.LeftUtc == null).Select(m => m.StudentId).ToListAsync(cancellationToken)).ToHashSet();
        foreach (var squad in seed.Squads.Where(q => !squads.Contains(q.Id)))
        {
            var members = seed.SquadMembers.Where(m => m.SquadId == squad.Id).ToList();
            if (!members.All(m => students.ContainsKey(m.StudentId))) continue;
            if (members.Any(m => m.LeftUtc == null && inSquad.Contains(m.StudentId))) continue;
            if (squad.MonitorId is { } monitor && !mentors.Contains(monitor)) squad.MonitorId = null;
            var sprints = seed.Sprints.Where(x => x.SquadId == squad.Id).ToList();
            // Its project too, unless the catalog has it already.
            if (squad.ProjectId is { } projectId && !db.Projects.Local.Any(p => p.Id == projectId)
                && !await db.Projects.AnyAsync(p => p.Id == projectId, cancellationToken))
            {
                if (seed.Projects.SingleOrDefault(p => p.Id == projectId) is { } project) db.Projects.Add(project);
                else squad.ProjectId = null;
            }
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

    /// <summary>The grown-up avatar of each seeded mentor (a man or a woman, as the mentor), from mentors.json (21 Oct 2026).</summary>
    internal async Task SyncMentorPhotosAsync(CancellationToken cancellationToken)
    {
        var photos = SeedContent.Read<MentorsFile>("mentors.json").Mentors.ToDictionary(m => SeedIds.For("mentor", m.Key), m => m.PhotoUrl);
        var ids = photos.Keys.ToList();
        foreach (var mentor in await db.Mentors.Where(m => ids.Contains(m.Id)).ToListAsync(cancellationToken))
            mentor.PhotoUrl = photos[mentor.Id];
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Demo students added to school.json after the database was loaded (the Code Crafters of 21 Oct 2026), with their
    /// learning history. They sign in with the demo password when it is set; otherwise they are left out.
    /// </summary>
    internal async Task AddNewDemoStudentsAsync(CancellationToken cancellationToken)
    {
        var password = seedOptions.Value.StudentPassword;
        if (string.IsNullOrWhiteSpace(password)) return;
        var seed = DemoSeedBuilder.Build(SeedContent.Load(), xpOptions.Value, passwordHasher.Hash(password), clock.GetUtcNow().UtcDateTime);
        var known = (await db.Users.Select(u => u.Id).ToListAsync(cancellationToken)).ToHashSet();
        var added = seed.Students.Where(s => !known.Contains(s.Id) && s.SchoolId == seed.SchoolId).Select(s => s.Id).ToHashSet();
        if (added.Count == 0 || !await db.Schools.AnyAsync(x => x.Id == seed.SchoolId, cancellationToken)) return;
        var mentors = (await db.Mentors.Select(m => m.Id).ToListAsync(cancellationToken)).ToHashSet();

        db.Users.AddRange(seed.Users.Where(u => added.Contains(u.Id)));
        db.Students.AddRange(seed.Students.Where(s => added.Contains(s.Id)));
        db.Parents.AddRange(seed.Parents.Where(x => added.Contains(x.StudentId)));
        var interviews = seed.DiscoveryInterviews.Where(i => added.Contains(i.StudentId)).ToList();
        db.DiscoveryInterviews.AddRange(interviews);
        db.DiscoveryAnswers.AddRange(interviews.SelectMany(i => i.Answers));
        db.DiscoveryRecommendations.AddRange(interviews.SelectMany(i => i.Recommendations));
        db.StudentTracks.AddRange(seed.StudentTracks.Where(x => added.Contains(x.StudentId)));
        db.TrackVideoViews.AddRange(seed.TrackVideoViews.Where(x => added.Contains(x.StudentId)));
        db.TrackQuizAttempts.AddRange(seed.TrackQuizAttempts.Where(x => added.Contains(x.StudentId)));
        db.LessonProgress.AddRange(seed.LessonProgress.Where(x => added.Contains(x.StudentId)));
        db.LevelExamAttempts.AddRange(seed.LevelExamAttempts.Where(x => added.Contains(x.StudentId)));
        db.StudentBadges.AddRange(seed.StudentBadges.Where(x => added.Contains(x.StudentId)));
        db.MentorAssignments.AddRange(seed.MentorAssignments.Where(x => added.Contains(x.StudentId) && mentors.Contains(x.MentorId)));
        db.XpTransactions.AddRange(seed.XpTransactions.Where(x => added.Contains(x.StudentId)));
        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();
    }

    private static readonly (string Title, int Points, SquadTaskStatus Status)[] TeamAccountTasks =
    [
        ("Build the main page of the project", 3, SquadTaskStatus.Done),
        ("Connect the page to the team's API", 3, SquadTaskStatus.InProgress),
        ("Make every page work on phones", 2, SquadTaskStatus.ToDo),
    ];

    /// <summary>
    /// Real accounts of team-accounts.json join their demo squad (21 Oct 2026): a student alone in a squad they formed moves
    /// there, with a few tasks, a place in the squad's completed project (with links) and a passed practice interview of
    /// their track. A student already in a squad with others stays where they are.
    /// </summary>
    internal async Task PlaceTeamAccountsAsync(CancellationToken cancellationToken)
    {
        var accounts = SeedContent.Read<TeamAccountsFile>("team-accounts.json").Accounts;
        var now = clock.GetUtcNow().UtcDateTime;
        var xp = xpOptions.Value;
        foreach (var account in accounts)
        {
            var email = Domain.People.User.NormalizeEmail(account.Email);
            var student = await db.Students.Include(x => x.User).SingleOrDefaultAsync(x => x.User.Email == email, cancellationToken);
            var squad = await db.Squads.SingleOrDefaultAsync(q => q.Id == SeedIds.For("squad", account.SquadKey), cancellationToken);
            if (student is null || squad is null) continue;

            var current = await db.SquadMembers.SingleOrDefaultAsync(m => m.StudentId == student.Id && m.LeftUtc == null, cancellationToken);
            if (current is not null && current.SquadId != squad.Id)
            {
                if (await db.SquadMembers.AnyAsync(m => m.SquadId == current.SquadId && m.StudentId != student.Id, cancellationToken)) continue;
                await RemoveSoloSquadAsync(current.SquadId, cancellationToken);
                current = null;
            }

            var sprint = await db.Sprints.Where(x => x.SquadId == squad.Id && x.Status == SprintStatus.Active).FirstOrDefaultAsync(cancellationToken);
            if (current is null)
            {
                if (await db.SquadMembers.AnyAsync(m => m.SquadId == squad.Id && m.LeftUtc == null && m.Role == account.Role, cancellationToken)) continue;
                var joined = await db.SquadMembers.Where(m => m.SquadId == squad.Id).Select(m => (DateTime?)m.JoinedUtc).MinAsync(cancellationToken) ?? now;
                db.SquadMembers.Add(new Domain.Interns.SquadMember { SquadId = squad.Id, StudentId = student.Id, Role = account.Role, JoinedUtc = joined });
                db.ActivityEvents.Add(new Domain.Activity.ActivityEvent(student.Id, student.SchoolId, ActivityType.SquadJoined, "Joined a squad", squad.Id, now));
            }

            if (sprint is not null && !await db.SquadTasks.AnyAsync(t => t.SprintId == sprint.Id && t.AssigneeStudentId == student.Id, cancellationToken))
            {
                var order = await db.SquadTasks.Where(t => t.SprintId == sprint.Id).Select(t => (int?)t.SortOrder).MaxAsync(cancellationToken) ?? 0;
                foreach (var (title, points, status) in TeamAccountTasks)
                {
                    var task = new Domain.Interns.SquadTask { SprintId = sprint.Id, AssigneeStudentId = student.Id, Title = title, StoryPoints = points, SortOrder = ++order };
                    var when = now.AddHours(-20 + order);
                    task.SeedStatus(status, when);
                    db.SquadTasks.Add(task);
                    if (status == SquadTaskStatus.Done && !await db.XpTransactions.AnyAsync(x => x.StudentId == student.Id && x.Reason == XpReason.TaskDone && x.SourceId == task.Id, cancellationToken))
                        db.XpTransactions.Add(student.AwardXp(XpReason.TaskDone, task.Id, xp.TaskDone, when));
                }
            }

            await AddToPastProjectAsync(student.Id, account, squad.Id, cancellationToken);
            await AddPracticeInterviewAsync(student, now, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>A squad only this student was ever in: it goes with its sprints, tasks and links.</summary>
    private async Task RemoveSoloSquadAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var sprints = await db.Sprints.Where(x => x.SquadId == squadId).ToListAsync(cancellationToken);
        var sprintIds = sprints.Select(x => x.Id).ToList();
        db.SquadTasks.RemoveRange(await db.SquadTasks.Where(t => sprintIds.Contains(t.SprintId)).ToListAsync(cancellationToken));
        db.LeaveRequests.RemoveRange(await db.LeaveRequests.Where(l => l.SquadId == squadId).ToListAsync(cancellationToken));
        db.PeerReviews.RemoveRange(await db.PeerReviews.Where(r => r.SquadId == squadId).ToListAsync(cancellationToken));
        db.ProjectActivities.RemoveRange(await db.ProjectActivities.Where(a => a.SquadId == squadId).ToListAsync(cancellationToken));
        db.SquadWorkLinks.RemoveRange(await db.SquadWorkLinks.Where(l => l.SquadId == squadId).ToListAsync(cancellationToken));
        db.SquadReviews.RemoveRange(await db.SquadReviews.Where(r => r.SquadId == squadId).ToListAsync(cancellationToken));
        db.Sprints.RemoveRange(sprints);
        db.SquadMembers.RemoveRange(await db.SquadMembers.Where(m => m.SquadId == squadId).ToListAsync(cancellationToken));
        db.Squads.RemoveRange(await db.Squads.Where(q => q.Id == squadId).ToListAsync(cancellationToken));
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The account joins the completed project of its squad's members, with its tasks done and its links.</summary>
    private async Task AddToPastProjectAsync(Guid studentId, TeamAccount account, Guid squadId, CancellationToken cancellationToken)
    {
        var seedMembers = await db.SquadMembers.Where(m => m.SquadId == squadId && m.StudentId != studentId).Select(m => m.StudentId).ToListAsync(cancellationToken);
        var past = await db.SquadMembers.Where(m => seedMembers.Contains(m.StudentId) && m.LeftUtc != null && m.Squad.ProjectStatus == ProjectStatus.Completed)
            .Select(m => new { m.SquadId, m.JoinedUtc, m.SubmittedUtc, m.LeftUtc }).FirstOrDefaultAsync(cancellationToken);
        if (past is null || await db.SquadMembers.AnyAsync(m => m.SquadId == past.SquadId && m.StudentId == studentId, cancellationToken)) return;

        db.SquadMembers.Add(new Domain.Interns.SquadMember
        {
            SquadId = past.SquadId, StudentId = studentId, Role = account.Role, JoinedUtc = past.JoinedUtc, SubmittedUtc = past.SubmittedUtc, LeftUtc = past.LeftUtc,
        });
        var sprint = await db.Sprints.Where(x => x.SquadId == past.SquadId).FirstOrDefaultAsync(cancellationToken);
        if (sprint is not null)
        {
            var order = await db.SquadTasks.Where(t => t.SprintId == sprint.Id).Select(t => (int?)t.SortOrder).MaxAsync(cancellationToken) ?? 0;
            foreach (var (title, points, _) in TeamAccountTasks.Take(2))
            {
                var task = new Domain.Interns.SquadTask { SprintId = sprint.Id, AssigneeStudentId = studentId, Title = title, StoryPoints = points, SortOrder = ++order };
                task.SeedStatus(SquadTaskStatus.Done, past.JoinedUtc.AddDays(3 + order % 7));
                db.SquadTasks.Add(task);
            }
        }
        var project = await db.Squads.Where(q => q.Id == past.SquadId).Select(q => q.ProjectTitle).SingleAsync(cancellationToken);
        var slug = new string(project.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
        foreach (var kind in Domain.Interns.SquadWorkLink.For(account.Role))
        {
            var url = kind switch
            {
                WorkLinkKind.GitHub => $"https://github.com/junior-hub-demo/{slug}-{account.Role.ToString().ToLowerInvariant()}",
                WorkLinkKind.LiveSite => $"https://{slug}.vercel.app",
                WorkLinkKind.Figma => $"https://www.figma.com/design/{SeedIds.For("link-code", slug).ToString("N")[..12]}/{slug}",
                _ => $"https://drive.google.com/file/d/{SeedIds.For("link-code", slug).ToString("N")[..12]}/view",
            };
            db.SquadWorkLinks.Add(new Domain.Interns.SquadWorkLink(past.SquadId, studentId, kind, url, past.LeftUtc!.Value.AddDays(-2)));
        }
    }

    /// <summary>A passed practice interview of the student's track, with its certificate and XP, unless they applied already.</summary>
    private async Task AddPracticeInterviewAsync(Domain.People.Student student, DateTime now, CancellationToken cancellationToken)
    {
        if (student.ActiveTrackId is not { } trackId) return;
        var job = await db.JobPostings.Where(j => j.TrackId == trackId).OrderBy(j => j.SortOrder).FirstOrDefaultAsync(cancellationToken);
        if (job is null || await db.JobApplications.AnyAsync(a => a.StudentId == student.Id && a.JobPostingId == job.Id, cancellationToken)) return;
        var questions = await db.RecruitmentQuestions.Where(q => q.JobPostingId == job.Id).OrderBy(q => q.SortOrder).ToListAsync(cancellationToken);
        if (questions.Count != Domain.Common.BusinessRules.RecruitmentQuestionCount) return;

        var application = new Domain.Recruitment.JobApplication(student.Id, job.Id, now.AddDays(-1));
        var answers = questions.Select((q, i) => i == 0 ? (q.CorrectOptionIndex + 1) % q.Options.Count : q.CorrectOptionIndex).ToList();
        var attempt = application.RecordAttempt(answers, questions.Count - 1, now.AddDays(-1).AddMinutes(20));
        var code = "JH-SIM-" + new string(SeedIds.For("certificate", application.Id.ToString()).ToString("N").ToUpperInvariant().Take(6).ToArray());
        if (await db.SimulationCertificates.AnyAsync(c => c.CertificateCode == code, cancellationToken)) return;
        var certificate = attempt.IssueCertificate(code, attempt.CompletedUtc);
        db.JobApplications.Add(application);
        db.SimulationAttempts.Add(attempt);
        db.SimulationCertificates.Add(certificate);
        if (!await db.XpTransactions.AnyAsync(x => x.StudentId == student.Id && x.Reason == XpReason.SimulationCompleted && x.SourceId == job.Id, cancellationToken))
            db.XpTransactions.Add(student.AwardXp(XpReason.SimulationCompleted, job.Id, xpOptions.Value.SimulationCompleted, attempt.CompletedUtc));
        db.ActivityEvents.Add(new Domain.Activity.ActivityEvent(student.Id, student.SchoolId, ActivityType.SimulationCompleted,
            $"Passed the practice interview for {job.Role}", job.Id, attempt.CompletedUtc));
    }

    /// <summary>
    /// Every student shows an avatar of their gender (21 Oct 2026): a student who never said gets the gender of their first
    /// name when it is on the list, and a missing avatar or one of the other gender becomes a smiling one of theirs.
    /// </summary>
    internal async Task FixGendersAndAvatarsAsync(CancellationToken cancellationToken)
    {
        foreach (var student in await db.Students.Include(s => s.User).ToListAsync(cancellationToken))
        {
            if (student.Gender is null && FirstNames.GenderOf(student.User.FullName) is { } guessed) student.SetGender(guessed);
            if (student.Gender is not { } gender || Application.Students.ChangeAvatarHandler.IsFor(student.PhotoUrl, gender)) continue;
            var character = (gender == Gender.Male ? "boy-" : "girl-") + (Math.Abs(student.Id.GetHashCode() % 4) + 1);
            student.PhotoUrl = Application.Students.ChangeAvatarHandler.PathOf($"{character}-smile");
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
        await ChatHistoryImport.EnsureAsync(db, cancellationToken);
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
        await new MentorWorkspaceSeed(db, clock).FillAsync(cancellationToken);
        await new TeacherWorkspaceSeed(db, clock).FillAsync(cancellationToken);
        await new CurriculumLibrarySeed(db, clock).FillAsync(cancellationToken);
        await EnsureAdminAsync(cancellationToken);
        await new TrackCertificateSeed(db, clock, seed.Students.Select(s => s.Id).ToList()).FillAsync(cancellationToken);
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
