using JuniorHub.Application.Teachers;
using JuniorHub.Application.TeachingAi;
using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using JuniorHub.Domain.Mentorship;
using JuniorHub.Domain.Tracks;
using JuniorHub.Domain.People;
using JuniorHub.Domain.Platform;
using JuniorHub.Domain.Teaching;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>
/// The rest of the platform's demo activity (26 Oct 2026), so no admin, mentor or teacher page opens empty: settings, admin
/// announcements, teachers and classes of the extra schools, mentors' extra tracks and requests, time off, notes on students,
/// mentor announcements, reports to the admin, sprint date changes, review drafts, use cases, teachers' video links and
/// notifications. Only demo accounts, schools and squads are used, every row has an id from <see cref="SeedIds"/> and only
/// missing rows are added, so it runs at every start-up without touching live data. The real mentors in Showcase:MentorEmails
/// get notes, announcements, reports, date changes, review drafts and notifications too, about demo students and squads only;
/// their tracks and time off are left as they are.
/// </summary>
internal sealed class PlatformActivitySeed(JuniorHubDbContext db, TimeProvider clock, IReadOnlyCollection<string>? realMentorEmails = null)
{
    private const int Grade = 9;
    private const string TeacherDomain = "teachers.juniorhub.demo";

    private DateTime _now;
    private HashSet<Guid> _schools = [];
    private List<Guid> _demoMentors = [];
    /// <summary>The demo mentors and the real ones of Showcase:MentorEmails.</summary>
    private List<Guid> _mentors = [];

    public async Task FillAsync(CancellationToken cancellationToken)
    {
        _now = clock.GetUtcNow().UtcDateTime;
        var content = SeedContent.Load();
        _schools = new[] { content.School.School.Key }.Concat(ExtraSchools.Schools.Select(s => s.Key))
            .Select(k => SeedIds.For("school", k)).ToHashSet();
        var demoMentors = content.Mentors.Mentors.Select(m => SeedIds.For("mentor", m.Key)).ToList();
        _demoMentors = await db.Mentors.Where(m => demoMentors.Contains(m.Id)).OrderBy(m => m.FullName).Select(m => m.Id).ToListAsync(cancellationToken);
        var emails = (realMentorEmails ?? []).Where(e => !string.IsNullOrWhiteSpace(e)).Select(User.NormalizeEmail).ToList();
        var real = await db.Users.Where(u => emails.Contains(u.Email) && u.Role == UserRole.Mentor && db.Mentors.Any(m => m.Id == u.Id))
            .OrderBy(u => u.Email).Select(u => u.Id).ToListAsync(cancellationToken);
        _mentors = [.. _demoMentors, .. real.Except(_demoMentors)];

        await AddSettingsAsync(cancellationToken);
        await AddAdminAnnouncementsAsync(cancellationToken);
        await AddSchoolTeachersAsync(cancellationToken);
        await AddClassMembershipsAsync(cancellationToken);
        await AddMentorTracksAsync(cancellationToken);
        await AddMentorChangeRequestsAsync(cancellationToken);
        await AddTrackChangeRequestsAsync(cancellationToken);
        await AddTimeOffAsync(cancellationToken);
        await AddStudentNotesAsync(cancellationToken);
        await AddMentorAnnouncementsAsync(cancellationToken);
        await AddMentorReportsAsync(cancellationToken);
        await AddSprintDateChangesAsync(cancellationToken);
        await AddReviewDraftsAsync(cancellationToken);
        await AddUseCasesAsync(cancellationToken);
        await AddVideoLinksAsync(cancellationToken);
        await AddConceptLessonsAsync(cancellationToken);
        await AddNotificationsAsync(cancellationToken);
    }

    // Admin -----------------------------------------------------------------------------------------

    private async Task AddSettingsAsync(CancellationToken cancellationToken)
    {
        if (await db.PlatformSettings.AnyAsync(cancellationToken)) return;
        db.PlatformSettings.Add(PlatformSettings.Defaults(_now));
        await db.SaveChangesAsync(cancellationToken);
    }

    private static readonly (string Key, string Title, string Body, AnnouncementAudience Audience, bool Pinned, int DaysAgo, int? ExpiresInDays, bool Draft, int? PublishInDays)[] AdminAnnouncements =
    [
        ("welcome-term", "Welcome to the new term!", "Your tracks, mentors and squads are ready. Open your dashboard to see what is new this week.", AnnouncementAudience.Everyone, true, 12, null, false, null),
        ("hackathon", "Junior Hub Hackathon on 15 November", "Squads can join the first Junior Hub hackathon. Pick a school problem, build a fix in 48 hours and present it to the judges.", AnnouncementAudience.Students, true, 6, 25, false, null),
        ("mentor-reviews", "Project reviews are due this week", "Please review the projects waiting for you before Thursday, so the students get their scores before the next sprint.", AnnouncementAudience.Mentors, false, 3, 10, false, null),
        ("teacher-links", "New: link track videos to your lessons", "Teachers can now link a Junior Hub video to a school lesson and the students get a short check after watching.", AnnouncementAudience.Teachers, false, 4, null, false, null),
        ("maintenance", "Short maintenance on Friday night", "The platform will be offline for about 30 minutes on Friday at 2 AM Cairo time while we upgrade the servers.", AnnouncementAudience.Everyone, false, 1, 4, false, null),
        ("summer-camp", "Summer coding camp was a success", "Thank you to the 300 students who joined the summer camp. The best projects are now in the gallery.", AnnouncementAudience.Everyone, false, 70, -40, false, null),
        ("certificates", "Certificates for finished projects", "Squads that finish a project this month get a signed certificate in their profile.", AnnouncementAudience.Students, false, 0, null, false, 3),
        ("mentor-meetup", "Mentors' monthly meet-up", "Draft: agenda for the next mentors' meet-up, to be confirmed.", AnnouncementAudience.Mentors, false, 0, null, true, null),
    ];

    private async Task AddAdminAnnouncementsAsync(CancellationToken cancellationToken)
    {
        if (await AdminIdAsync(cancellationToken) is not { } admin) return;
        var rows = AdminAnnouncements.Select(a => new Announcement
        {
            Id = SeedIds.For("announcement", a.Key),
            Title = a.Title,
            Body = a.Body,
            Audience = a.Audience,
            IsPinned = a.Pinned,
            ExpiresUtc = a.ExpiresInDays is { } days ? _now.AddDays(days) : null,
            IsDraft = a.Draft,
            PublishAtUtc = a.PublishInDays is { } publish ? _now.AddDays(publish) : null,
            CreatedById = admin,
            CreatedUtc = _now.AddDays(-a.DaysAgo),
            UpdatedUtc = _now.AddDays(-a.DaysAgo),
        }).ToList();
        await AddMissingAsync(rows, cancellationToken);
    }

    // Teachers and classes ------------------------------------------------------------------------

    private static readonly (string First, string Last, SchoolSubject[] Subjects)[] TeacherNames =
    [
        ("Hoda", "Mansour", [SchoolSubject.Math, SchoolSubject.Physics]), ("Amal", "Ragab", [SchoolSubject.Language]),
        ("Tamer", "Fouad", [SchoolSubject.Science, SchoolSubject.Biology]), ("Samar", "Helmy", [SchoolSubject.Language]),
        ("Wael", "Zaki", [SchoolSubject.Math]), ("Eman", "Shaker", [SchoolSubject.Chemistry, SchoolSubject.Science]),
        ("Hesham", "Barakat", [SchoolSubject.Physics]), ("Rasha", "Gaber", [SchoolSubject.Language]),
        ("Faisal", "Alotaibi", [SchoolSubject.Math, SchoolSubject.Science]), ("Noura", "Alqahtani", [SchoolSubject.Language]),
    ];

    /// <summary>
    /// Two approved teachers per extra school with their Grade 9 classes, and three teachers who signed up and wait for the
    /// admin. They sign in with the demo students' password.
    /// </summary>
    private async Task AddSchoolTeachersAsync(CancellationToken cancellationToken)
    {
        var demoEmail = User.NormalizeEmail(SeedContent.Load().School.DemoStudentEmail);
        var hash = await db.Users.Where(u => u.Email == demoEmail).Select(u => u.PasswordHash).SingleOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(hash)) return;

        var codes = (await db.SchoolClasses.Select(c => c.JoinCode).ToListAsync(cancellationToken)).ToHashSet();
        foreach (var (spec, s) in ExtraSchools.Schools.Select((s, i) => (s, i)))
        {
            var schoolId = SeedIds.For("school", spec.Key);
            if (!await db.Schools.AnyAsync(x => x.Id == schoolId, cancellationToken)) continue;
            for (var t = 0; t < 2; t++)
            {
                var (first, last, subjects) = TeacherNames[(s * 2 + t) % TeacherNames.Length];
                await EnsureTeacherAsync($"{spec.Key}/{t}", $"{first} {last}", schoolId, subjects, hash, approved: true, -40 + s, cancellationToken);
            }

            var names = await db.Students.Where(x => x.SchoolId == schoolId && x.Grade == Grade && x.ClassName != null)
                .Select(x => x.ClassName!).Distinct().ToListAsync(cancellationToken);
            var classes = await db.SchoolClasses.Where(c => c.SchoolId == schoolId && c.Grade == Grade).Select(c => c.Name).ToListAsync(cancellationToken);
            foreach (var name in names.Except(classes).Order())
            {
                string code;
                do code = ClassCodes.Random(); while (!codes.Add(code));
                db.SchoolClasses.Add(new SchoolClass(schoolId, Grade, name, code, _now.AddDays(-30)) { Id = SeedIds.For("school-class", $"{spec.Key}/{name}") });
            }
            await db.SaveChangesAsync(cancellationToken);
        }

        // Teachers who signed up and wait for the admin's approval.
        var demoSchool = SeedIds.For("school", SeedContent.Load().School.School.Key);
        (string Key, string Name, Guid School, SchoolSubject[] Subjects)[] waiting =
        [
            ("waiting/1", "Marwa Darwish", demoSchool, [SchoolSubject.Biology]),
            ("waiting/2", "Khaled Ezzat", SeedIds.For("school", ExtraSchools.Schools[0].Key), [SchoolSubject.Math]),
            ("waiting/3", "Huda Alharbi", SeedIds.For("school", ExtraSchools.Schools[^1].Key), [SchoolSubject.Language]),
        ];
        foreach (var w in waiting.Where(w => _schools.Contains(w.School)))
            if (await db.Schools.AnyAsync(x => x.Id == w.School, cancellationToken))
                await EnsureTeacherAsync(w.Key, w.Name, w.School, w.Subjects, hash, approved: false, -2, cancellationToken);
    }

    private async Task EnsureTeacherAsync(
        string key, string name, Guid schoolId, SchoolSubject[] subjects, string hash, bool approved, int daysAgo, CancellationToken cancellationToken)
    {
        var id = SeedIds.For("teacher", key);
        var email = User.NormalizeEmail($"{name.ToLowerInvariant().Replace(' ', '.')}@{TeacherDomain}");
        if (await db.Users.AnyAsync(u => u.Id == id || u.Email == email, cancellationToken)) return;
        var user = User.Register(id, email, hash, name, $"0100{Math.Abs(id.GetHashCode()) % 10000000:0000000}", _now.AddDays(daysAgo), UserRole.Teacher);
        user.ConfirmEmail();
        if (approved) user.Approve();
        db.Users.Add(user);
        db.Teachers.Add(new Teacher(id, schoolId, subjects, [Grade]));
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Every Grade 9 demo student joins the class of their class name; the last two of each class still ask to join.</summary>
    private async Task AddClassMembershipsAsync(CancellationToken cancellationToken)
    {
        var classes = await db.SchoolClasses.Where(c => _schools.Contains(c.SchoolId) && c.Grade == Grade).ToListAsync(cancellationToken);
        var students = await db.Students.Where(s => s.SchoolId != null && _schools.Contains(s.SchoolId.Value) && s.Grade == Grade && s.ClassName != null && s.User.Status == UserStatus.Active)
            .OrderBy(s => s.User.FullName).Select(s => new { s.Id, s.SchoolId, s.ClassName }).ToListAsync(cancellationToken);
        var existing = (await db.ClassMemberships.Select(m => new { m.ClassId, m.StudentId }).ToListAsync(cancellationToken))
            .Select(m => (m.ClassId, m.StudentId)).ToHashSet();
        foreach (var schoolClass in classes)
        {
            var members = students.Where(s => s.SchoolId == schoolClass.SchoolId && s.ClassName == schoolClass.Name).ToList();
            foreach (var (student, i) in members.Select((s, i) => (s, i)))
            {
                if (existing.Contains((schoolClass.Id, student.Id))) continue;
                var pending = members.Count > 4 && i >= members.Count - 2;
                db.ClassMemberships.Add(new ClassMembership(schoolClass.Id, student.Id,
                    pending ? ClassMembershipStatus.Pending : ClassMembershipStatus.Active, _now.AddDays(pending ? -1 : -20 + i % 10))
                {
                    Id = SeedIds.For("class-membership", $"{schoolClass.Id}/{student.Id}"),
                });
            }
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    // Mentors ---------------------------------------------------------------------------------------

    /// <summary>
    /// Extra tracks: five demo mentors were approved for a second track, four ask for one and two were turned down.
    /// </summary>
    private async Task AddMentorTracksAsync(CancellationToken cancellationToken)
    {
        var tracks = await db.Tracks.OrderBy(t => t.SortOrder).Select(t => t.Id).ToListAsync(cancellationToken);
        var own = await db.Mentors.Where(m => _demoMentors.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.TrackId, cancellationToken);
        var added = (await db.MentorTracks.Select(t => new { t.MentorId, t.TrackId }).ToListAsync(cancellationToken))
            .Select(t => (t.MentorId, t.TrackId)).ToHashSet();
        var requests = new List<MentorTrackRequest>();
        var approved = new List<MentorTrack>();
        foreach (var (mentor, i) in _demoMentors.Take(11).Select((m, i) => (m, i)))
        {
            var track = tracks[(tracks.IndexOf(own[mentor]) + 1 + i % 3) % tracks.Count];
            if (track == own[mentor] || added.Contains((mentor, track))) continue;
            var asked = _now.AddDays(-20 + i);
            var request = new MentorTrackRequest(mentor, track, Notes[i % Notes.Length], asked) { Id = SeedIds.For("mentor-track-request", $"{mentor}/{track}") };
            if (i < 5)
            {
                request.Approve(asked.AddDays(2));
                approved.Add(new MentorTrack(mentor, track, asked.AddDays(2)) { Id = SeedIds.For("mentor-track", $"{mentor}/{track}") });
            }
            else if (i >= 9) request.Reject("We have enough mentors in this track for now.", asked.AddDays(1));
            requests.Add(request);
        }
        await AddMissingAsync(requests, cancellationToken);
        await AddMissingAsync(approved, cancellationToken);
    }

    private static readonly string[] Notes =
    [
        "I worked on this for two years at my last company.",
        "I teach this to my team and would like to mentor students in it too.",
        "Many of my students ask about this track.",
    ];

    /// <summary>Students asking for another mentor of their track: five wait for the admin and three were turned down.</summary>
    private async Task AddMentorChangeRequestsAsync(CancellationToken cancellationToken)
    {
        var mentorsByTrack = (await db.Mentors.Where(m => _demoMentors.Contains(m.Id) && m.IsActive).Select(m => new { m.Id, m.TrackId }).ToListAsync(cancellationToken))
            .ToLookup(m => m.TrackId, m => m.Id);
        var open = await db.MentorAssignments
            .Where(a => a.EndedUtc == null && _demoMentors.Contains(a.MentorId) && db.Students.Any(s => s.Id == a.StudentId && s.SchoolId != null && _schools.Contains(s.SchoolId.Value)))
            .OrderBy(a => a.StartedUtc).ThenBy(a => a.StudentId).Take(80).ToListAsync(cancellationToken);
        var rows = new List<MentorChangeRequest>();
        foreach (var a in open)
        {
            if (rows.Count == 8) break;
            var other = mentorsByTrack[a.TrackId].FirstOrDefault(m => m != a.MentorId);
            if (other == Guid.Empty || rows.Any(r => r.StudentId == a.StudentId)) continue;
            var asked = _now.AddDays(-rows.Count - 1);
            var request = new MentorChangeRequest(a.StudentId, a.TrackId, a.MentorId, other, asked) { Id = SeedIds.For("mentor-change", a.StudentId.ToString()) };
            if (rows.Count >= 5) request.Reject("Your mentor has free times that fit your timetable. Talk to them first.", asked.AddHours(20));
            rows.Add(request);
        }
        await AddMissingAsync(rows, cancellationToken);
    }

    /// <summary>Students asking to change track (26 Oct 2026): four wait for the admin and two were turned down.</summary>
    private async Task AddTrackChangeRequestsAsync(CancellationToken cancellationToken)
    {
        var tracks = await db.Tracks.OrderBy(t => t.Code).Select(t => t.Id).ToListAsync(cancellationToken);
        var students = await db.Students
            .Where(s => s.ActiveTrackId != null && s.SchoolId != null && _schools.Contains(s.SchoolId.Value))
            .OrderBy(s => s.Id).Take(6).Select(s => new { s.Id, Focus = s.ActiveTrackId!.Value })
            .ToListAsync(cancellationToken);
        var rows = new List<TrackChangeRequest>();
        foreach (var (s, i) in students.Select((s, i) => (s, i)))
        {
            var other = tracks.Where(t => t != s.Focus).Skip(i % 3).FirstOrDefault();
            if (other == Guid.Empty) continue;
            var asked = _now.AddDays(-i - 1);
            var request = new TrackChangeRequest(s.Id, s.Focus, other, null, asked) { Id = SeedIds.For("track-change", s.Id.ToString()) };
            if (i >= 4) request.Reject("Finish the level you are in first, then ask again.", asked.AddHours(20));
            rows.Add(request);
        }
        await AddMissingAsync(rows, cancellationToken);
    }

    private async Task AddTimeOffAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(_now);
        var rows = new List<MentorTimeOff>();
        foreach (var (mentor, i) in _demoMentors.Select((m, i) => (m, i)))
        {
            if (i % 3 == 0)
                rows.Add(new MentorTimeOff(mentor, today.AddDays(9 + i % 5), today.AddDays(11 + i % 5), "Family trip", _now.AddDays(-3)) { Id = SeedIds.For("time-off", $"{mentor}/next") });
            if (i % 4 == 1)
                rows.Add(new MentorTimeOff(mentor, today.AddDays(-18), today.AddDays(-16), "Conference", _now.AddDays(-25)) { Id = SeedIds.For("time-off", $"{mentor}/past") });
            if (i % 5 == 2)
                rows.Add(new MentorTimeOff(mentor, today.AddDays(20), today.AddDays(20), "Exam day at university", _now.AddDays(-1)) { Id = SeedIds.For("time-off", $"{mentor}/day") });
        }
        await AddMissingAsync(rows, cancellationToken);
    }

    private static readonly (string Text, bool Shared)[] StudentNotes =
    [
        ("Learns fast and asks good questions. Ready for the intermediate lessons soon.", true),
        ("Struggles to plan the week. We agreed on two short study blocks a day.", false),
        ("Very good at design details; needs more practice explaining choices to the squad.", true),
        ("Missed one session because of exams. Follow up after the exam week.", false),
        ("Great progress on the project tasks this sprint. Keep sharing the links early.", true),
    ];

    /// <summary>Notes on up to five students of each demo mentor, some of them shared with the student.</summary>
    private async Task AddStudentNotesAsync(CancellationToken cancellationToken)
    {
        var assignments = await db.MentorAssignments.Where(a => a.EndedUtc == null && _mentors.Contains(a.MentorId) && db.Students.Any(st => st.Id == a.StudentId && st.SchoolId != null && _schools.Contains(st.SchoolId.Value)))
            .OrderBy(a => a.StartedUtc).ThenBy(a => a.StudentId).Select(a => new { a.MentorId, a.StudentId, a.StartedUtc }).ToListAsync(cancellationToken);
        var rows = new List<MentorStudentNote>();
        foreach (var group in assignments.GroupBy(a => a.MentorId))
            foreach (var (a, i) in group.Take(5).Select((a, i) => (a, i)))
                for (var n = 0; n < 1 + i % 2; n++)
                {
                    var (text, shared) = StudentNotes[(i + n * 2) % StudentNotes.Length];
                    var when = Max(a.StartedUtc.AddDays(1 + n * 3), _now.AddDays(-12 + n * 4 + i));
                    rows.Add(new MentorStudentNote(a.MentorId, a.StudentId, text, shared, Min(when, _now.AddHours(-2)))
                    {
                        Id = SeedIds.For("mentor-note", $"{a.MentorId}/{a.StudentId}/{n}"),
                    });
                }
        await AddMissingAsync(rows, cancellationToken);
    }

    private static readonly (string Title, string Body, string? Link, string Language)[] MentorMessages =
    [
        ("Office hours this week", "I have extra office hours on Thursday from 6 to 8 PM. Book a time if you are stuck on your project.", null, "en"),
        ("Read this before the review", "A short guide on how I review projects: what I check in the code, the design and your links.", "https://docs.juniorhub.demo/review-guide", "en"),
        ("موعد التسليم القادم", "تذكير: آخر موعد لتسليم مهام السبرنت يوم الخميس. شاركوا الروابط قبلها بيوم.", null, "ar"),
        ("Next sprint planning", "Next week we plan the last sprint. Think about what is left and what you want to show in the demo.", null, "en"),
    ];

    /// <summary>
    /// For each demo mentor: two announcements sent to their students and squads (with a notification each, most of them
    /// read), one scheduled and one draft.
    /// </summary>
    private async Task AddMentorAnnouncementsAsync(CancellationToken cancellationToken)
    {
        var mentees = (await db.MentorAssignments.Where(a => a.EndedUtc == null && _mentors.Contains(a.MentorId) && db.Students.Any(st => st.Id == a.StudentId && st.SchoolId != null && _schools.Contains(st.SchoolId.Value)))
            .Select(a => new { a.MentorId, a.StudentId }).ToListAsync(cancellationToken)).ToLookup(a => a.MentorId, a => a.StudentId);
        var squads = (await db.Squads.Where(q => q.MonitorId != null && _mentors.Contains(q.MonitorId.Value) && q.ProjectStatus != ProjectStatus.Completed)
            .Select(q => new { q.Id, MonitorId = q.MonitorId!.Value }).ToListAsync(cancellationToken)).ToLookup(q => q.MonitorId, q => q.Id);
        var members = (await db.SquadMembers.Where(m => m.LeftUtc == null).Select(m => new { m.SquadId, m.StudentId }).ToListAsync(cancellationToken))
            .ToLookup(m => m.SquadId, m => m.StudentId);
        var existing = (await db.MentorAnnouncements.Where(a => _mentors.Contains(a.MentorId)).Select(a => a.Id).ToListAsync(cancellationToken)).ToHashSet();

        foreach (var (mentor, i) in _mentors.Select((m, i) => (m, i)))
        {
            var mentorSquads = squads[mentor].Take(3).ToList();
            var recipients = mentees[mentor].Concat(mentorSquads.SelectMany(q => members[q])).Distinct().ToList();
            for (var n = 0; n < 4; n++)
            {
                var id = SeedIds.For("mentor-announcement", $"{mentor}/{n}");
                if (existing.Contains(id)) continue;
                var (title, body, link, language) = MentorMessages[(i + n) % MentorMessages.Length];
                var created = _now.AddDays(n < 2 ? -9 + n * 4 : -1).AddHours(-i);
                var announcement = new MentorAnnouncement(mentor, created) { Id = id };
                DateTime? sendAt = n == 2 ? _now.AddDays(2).Date.AddHours(16) : null;
                announcement.Edit(title, body, link, language, mentorSquads, includeMentees: true, sendAt, created);
                db.MentorAnnouncements.Add(announcement);
                if (n >= 2 || recipients.Count == 0) continue;

                announcement.MarkSent(recipients.Count, created);
                foreach (var (student, r) in recipients.Select((s, r) => (s, r)))
                {
                    var notification = new Notification(student, NotificationType.AnnouncementPublished, link ?? "/learner/dashboard", body, created,
                        $"إعلان جديد من مرشدك: {title}", $"New announcement from your mentor: {title}")
                    {
                        Id = SeedIds.For("notification", $"{id}/{student}"),
                    };
                    if ((r + n) % 4 != 0) notification.MarkRead(created.AddHours(2 + r % 20));
                    db.Notifications.Add(notification);
                    db.MentorAnnouncementRecipients.Add(new MentorAnnouncementRecipient
                    {
                        Id = SeedIds.For("mentor-announcement-recipient", $"{id}/{student}"),
                        AnnouncementId = id,
                        StudentId = student,
                        NotificationId = notification.Id,
                    });
                }
            }
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    private static readonly (MentorReportCategory Category, string Message, string? Reply)[] Reports =
    [
        (MentorReportCategory.InactiveMember, "One member has not opened the board for ten days and does not answer in the squad chat.", "Thank you. We called the parent and the student will be back on Sunday."),
        (MentorReportCategory.BrokenLink, "The live site link of the squad gives a 404 since yesterday.", null),
        (MentorReportCategory.ProjectProblem, "The squad's database host is down, so the backend member cannot finish the API this sprint.", "We moved them to a new free database. Please mark the sprint as delayed."),
        (MentorReportCategory.Behaviour, "Two members argued in the chat. I talked to both of them and it is calm now.", null),
        (MentorReportCategory.Other, "Can the squad present the final demo one week later? They have school exams.", "Yes, we approved a new end date for the last sprint."),
        (MentorReportCategory.InactiveMember, "A member left the squad chat and has no tasks done this sprint.", null),
    ];

    /// <summary>Reports from the monitors of the demo squads to the admin; half of them answered.</summary>
    private async Task AddMentorReportsAsync(CancellationToken cancellationToken)
    {
        var admin = await AdminIdAsync(cancellationToken);
        var squads = await DemoSquadsAsync(cancellationToken);
        var running = squads.Where(q => q.MonitorId is not null && q.ProjectStatus != ProjectStatus.Completed).ToList();
        // Twelve squads of demo mentors, then up to three of each real mentor.
        var monitored = running.Where(q => _demoMentors.Contains(q.MonitorId!.Value)).Take(12)
            .Concat(_mentors.Except(_demoMentors).SelectMany(m => running.Where(q => q.MonitorId == m).Take(3))).ToList();
        var members = (await db.SquadMembers.Where(m => m.LeftUtc == null).Select(m => new { m.SquadId, m.StudentId }).ToListAsync(cancellationToken))
            .ToLookup(m => m.SquadId, m => m.StudentId);
        var rows = new List<MentorReport>();
        foreach (var (squad, i) in monitored.Select((q, i) => (q, i)))
        {
            var (category, message, reply) = Reports[i % Reports.Length];
            var student = category is MentorReportCategory.InactiveMember or MentorReportCategory.Behaviour ? members[squad.Id].LastOrDefault() : (Guid?)null;
            var sent = _now.AddDays(-1 - i).AddHours(-3);
            var report = new MentorReport(squad.MonitorId!.Value, squad.Id, student == Guid.Empty ? null : student, category, message, sent)
            {
                Id = SeedIds.For("mentor-report", $"{squad.Id}/{i}"),
            };
            if (reply is not null && admin is { } adminId) report.Reply(adminId, reply, sent.AddHours(6));
            rows.Add(report);
        }
        await AddMissingAsync(rows, cancellationToken);
    }

    // Squads ----------------------------------------------------------------------------------------

    /// <summary>Monitors asking to move the end of a running sprint: four wait for the admin and two were turned down.</summary>
    private async Task AddSprintDateChangesAsync(CancellationToken cancellationToken)
    {
        var squads = (await DemoSquadsAsync(cancellationToken))
            .Where(q => q.MonitorId is not null && q.ProjectStatus == ProjectStatus.InProgress).ToDictionary(q => q.Id);
        var ids = squads.Keys.ToList();
        var active = await db.Sprints.Where(s => ids.Contains(s.SquadId) && s.Status == SprintStatus.Active)
            .OrderBy(s => s.SquadId).ToListAsync(cancellationToken);
        // Six of all the monitors, then two of each real mentor; theirs wait for the admin.
        var real = _mentors.Except(_demoMentors).ToHashSet();
        var first = active.Take(6).ToList();
        var sprints = first.Concat(active.Except(first).Where(s => real.Contains(squads[s.SquadId].MonitorId!.Value))
            .GroupBy(s => squads[s.SquadId].MonitorId).SelectMany(g => g.Take(2))).ToList();
        string[] reasons =
        [
            "The squad has school exams next week and asked for three more days.",
            "The backend member was sick for four days.",
            "The design changed after the client feedback, so the screens need to be rebuilt.",
        ];
        var rows = new List<SprintDateChangeRequest>();
        foreach (var (sprint, i) in sprints.Select((s, i) => (s, i)))
        {
            var asked = _now.AddDays(-i % 3 - 1);
            var request = new SprintDateChangeRequest(sprint.SquadId, sprint.Id, squads[sprint.SquadId].MonitorId!.Value, sprint.EndDate,
                sprint.EndDate.AddDays(3 + i % 3), reasons[i % reasons.Length], asked)
            {
                Id = SeedIds.For("sprint-date-change", sprint.Id.ToString()),
            };
            if (i is >= 4 and < 6) request.Reject("Please finish the planned tasks first; the demo date cannot move.", asked.AddHours(10));
            rows.Add(request);
        }
        await AddMissingAsync(rows, cancellationToken);
    }

    /// <summary>The monitor of each submitted demo squad started writing the squad's review.</summary>
    private async Task AddReviewDraftsAsync(CancellationToken cancellationToken)
    {
        var squads = (await DemoSquadsAsync(cancellationToken)).Where(q => q.MonitorId is not null && q.ProjectStatus == ProjectStatus.InReview).ToList();
        var drafted = (await db.SquadReviewDrafts.Select(d => new { d.SquadId, d.MentorId }).ToListAsync(cancellationToken))
            .Select(d => (d.SquadId, d.MentorId)).ToHashSet();
        foreach (var (squad, i) in squads.Select((q, i) => (q, i)))
        {
            if (drafted.Contains((squad.Id, squad.MonitorId!.Value))) continue;
            var draft = new SquadReviewDraft(squad.Id, squad.MonitorId.Value) { Id = SeedIds.For("review-draft", $"{squad.Id}/{squad.MonitorId}") };
            draft.Save(i % 2 == 0 ? ReviewDecision.Approved : null,
                i % 2 == 0 ? "The app works end to end and the design is consistent. Small fixes left in the README." : "Checked the links so far. Still need to try the mobile screens.",
                _now.AddHours(-2 - i));
            db.SquadReviewDrafts.Add(draft);
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    private static readonly (string Title, string Actor, SquadRole Role, string Description, string Pre, string Flow, string Accept)[] UseCases =
    [
        ("Sign in", "Student", SquadRole.Backend, "A student signs in with their school email.", "The student has an account.",
            "1. Open the app\n2. Enter email and password\n3. Press Sign in", "Wrong passwords show a clear message; the dashboard opens after a correct one."),
        ("Browse the main list", "Student", SquadRole.Frontend, "The student sees the main list of {0} and can search it.", "The student is signed in.",
            "1. Open the home page\n2. Type in the search box\n3. Open an item", "The list loads in under two seconds and the search filters as you type."),
        ("Design the key screens", "Designer", SquadRole.UIUX, "Screens for the main flow of {0}, on phone and desktop.", "The brief is agreed.",
            "1. Sketch the flow\n2. Build the screens in Figma\n3. Hand off to the developers", "Every screen has a phone and a desktop version and uses the style guide."),
        ("Test the main flow", "Tester", SquadRole.Testing, "Test cases for the main flow of {0}.", "The feature is on the test site.",
            "1. Write the test cases\n2. Run them\n3. Report the bugs on the board", "Every bug has steps to repeat it and a screenshot."),
        ("See the weekly numbers", "Admin", SquadRole.Data, "A small chart of how {0} is used each week.", "There is at least one week of data.",
            "1. Open the dashboard\n2. Pick a week", "The numbers match the database and the chart has a title and labels."),
    ];

    /// <summary>Four or five use cases for every demo squad that has none.</summary>
    private async Task AddUseCasesAsync(CancellationToken cancellationToken)
    {
        var squads = await DemoSquadsAsync(cancellationToken);
        var withCases = (await db.ProjectUseCases.Select(u => u.SquadId).Distinct().ToListAsync(cancellationToken)).ToHashSet();
        foreach (var (squad, i) in squads.Where(q => !withCases.Contains(q.Id)).Select((q, i) => (q, i)))
            foreach (var (u, n) in UseCases.Take(4 + i % 2).Select((u, n) => (u, n)))
                db.ProjectUseCases.Add(new ProjectUseCase
                {
                    Id = SeedIds.For("use-case", $"{squad.Id}/{n + 1}"),
                    SquadId = squad.Id,
                    Title = u.Title,
                    Actor = u.Actor,
                    Role = u.Role,
                    Description = string.Format(u.Description, squad.ProjectTitle),
                    Preconditions = u.Pre,
                    MainFlow = u.Flow,
                    AcceptanceCriteria = u.Accept,
                    SortOrder = n + 1,
                    CreatedUtc = (squad.ProjectRevealedUtc ?? _now.AddDays(-20)).AddHours(n),
                    UpdatedUtc = (squad.ProjectRevealedUtc ?? _now.AddDays(-20)).AddHours(n),
                });
        await db.SaveChangesAsync(cancellationToken);
    }

    // Teachers' video links -----------------------------------------------------------------------

    private static readonly (string TrackCode, SchoolSubject Subject, string Title, string Text, string[] Summary, (string Q, string[] Options, int Answer, string Why)[] Quiz)[] VideoLinks =
    [
        ("DATA", SchoolSubject.Math, "Averages in real data", "The video uses the mean of a list of numbers, the same as our statistics lesson.",
            ["Data is a list of facts about something.", "The mean adds the values and divides by how many there are.", "Charts help us see patterns."],
            [("What is the mean of 2, 4 and 6?", ["3", "4", "6"], 1, "2 + 4 + 6 = 12, and 12 ÷ 3 = 4."),
             ("Which chart shows a change over time best?", ["Line chart", "Pie chart", "Table"], 0, "A line chart joins the points in time order.")]),
        ("AI", SchoolSubject.Science, "How machines learn from examples", "Like an experiment, the model tries, checks the result and changes its guess.",
            ["An AI model learns from many examples.", "It makes a guess and checks if it was right.", "More good examples make better guesses."],
            [("What does a model learn from?", ["Examples", "Luck", "Colours"], 0, "It finds patterns in the examples it sees."),
             ("Which step is like checking an experiment's result?", ["Training", "Testing", "Drawing"], 1, "Testing compares the guesses with the right answers.")]),
        ("FRONTEND", SchoolSubject.Math, "Coordinates on a web page", "Every element on a page has an x and a y position, like points on a graph.",
            ["A web page is a grid of pixels.", "Positions are measured from the top left corner.", "Changing x moves things left and right."],
            [("Where is the point (0, 0) on a web page?", ["Top left", "Centre", "Bottom right"], 0, "Pages count from the top left corner."),
             ("Moving an element down changes which value?", ["x", "y", "Both"], 1, "Up and down is the y value.")]),
        ("GAMING", SchoolSubject.Physics, "Gravity in games", "Games use speed and acceleration from our motion lessons to make jumps look real.",
            ["Gravity pulls objects down at a steady rate.", "Speed changes a little every frame.", "A jump is speed up, then gravity brings it down."],
            [("What makes a game character fall after a jump?", ["Gravity", "Friction", "Light"], 0, "The game adds a downward acceleration every frame."),
             ("If speed increases every second, the motion is…", ["Constant", "Accelerated", "Stopped"], 1, "A changing speed means acceleration.")]),
    ];

    /// <summary>The demo school's science teacher linked four track videos to school lessons, and most of the class answered the check.</summary>
    private async Task AddVideoLinksAsync(CancellationToken cancellationToken)
    {
        var schoolId = SeedIds.For("school", SeedContent.Load().School.School.Key);
        var teacherId = SeedIds.For("teacher", "nour-adel");
        if (!await db.Teachers.AnyAsync(t => t.Id == teacherId, cancellationToken)) return;
        var tracks = await db.Tracks.ToDictionaryAsync(t => t.Code, t => t.Id, cancellationToken);
        var videos = (await db.TrackVideos.OrderBy(v => v.SortOrder).Select(v => new { v.Id, v.TrackId }).ToListAsync(cancellationToken))
            .GroupBy(v => v.TrackId).ToDictionary(g => g.Key, g => g.First().Id);
        var students = await db.Students.Where(s => s.SchoolId == schoolId && s.Grade == Grade && s.User.Status == UserStatus.Active)
            .OrderBy(s => s.User.FullName).Select(s => s.Id).ToListAsync(cancellationToken);

        var links = new List<VideoSubjectLink>();
        var checks = new List<VideoLinkCheck>();
        foreach (var (l, i) in VideoLinks.Select((l, i) => (l, i)))
        {
            if (!tracks.TryGetValue(l.TrackCode, out var track) || !videos.TryGetValue(track, out var video)) continue;
            var created = _now.AddDays(-10 + i * 2);
            var link = new VideoSubjectLink
            {
                Id = SeedIds.For("video-link", $"{teacherId}/{l.TrackCode}"),
                TeacherId = teacherId,
                SchoolId = schoolId,
                Grade = Grade,
                TrackVideoId = video,
                Subject = l.Subject,
                SummaryJson = TeachingJson.Write(l.Summary),
                LinkTitle = l.Title,
                LinkText = l.Text,
                QuestionsJson = TeachingJson.Write(l.Quiz.Select(q => new QuizQuestion(q.Q, q.Options, q.Answer, q.Why)).ToList()),
                CreatedUtc = created,
                UpdatedUtc = created,
            };
            links.Add(link);
            foreach (var (student, s) in students.Select((x, s) => (x, s)).Where(x => (x.s + i) % 4 != 0))
            {
                var answers = l.Quiz.Select((q, k) => (s + k + i) % 5 == 0 ? (q.Answer + 1) % q.Options.Length : q.Answer).ToList();
                checks.Add(new VideoLinkCheck
                {
                    Id = SeedIds.For("video-link-check", $"{link.Id}/{student}"),
                    LinkId = link.Id,
                    StudentId = student,
                    Correct = answers.Where((a, k) => a == l.Quiz[k].Answer).Count(),
                    Total = l.Quiz.Length,
                    AnswersJson = TeachingJson.Write(answers),
                    AnsweredUtc = Min(created.AddHours(5 + s * 3), _now.AddHours(-1)),
                });
            }
        }
        await AddMissingAsync(links, cancellationToken);
        await AddMissingAsync(checks, cancellationToken);
    }

    // AI concept videos ------------------------------------------------------------------------------

    private static readonly string[] ComputerVisionSummary =
    [
        "الرؤية الحاسوبية بتخلّي الكمبيوتر يفهم الصور والفيديو زي ما الإنسان بيفهمها.",
        "الكاميرا بتحوّل الصورة لأرقام (بكسلات)، ونموذج متدرّب بيدوّر فيها على حواف وأشكال لحد ما يعرف الأجسام.",
        "فتح الموبايل بالوش، والعربيات اللي بتسوق نفسها، وقراءة الأشعة، واكتشاف أمراض النبات من صورة.",
    ];

    private static readonly (string Q, string[] Options, int Answer, string Why)[] ComputerVisionQuiz =
    [
        ("إيه الجزء في الكاميرا اللي بيجمّع الضوء؟", ["الشاشة", "العدسة", "البطارية", "الميكروفون"], 1, "العدسة بتجمّع الضوء وتركّزه، زي ما درسنا في البصريات."),
        ("الكمبيوتر بيشوف الصورة إزاي؟", ["عين صغيرة", "لونين بس", "مصفوفة أرقام (بكسلات)", "صوت"], 2, "كل بكسل في الصورة أرقام، والذكاء الاصطناعي بيحسب عليها."),
    ];

    /// <summary>
    /// The concept videos of the AI Integration page, and the demo teacher's Computer Vision ↔ Physics lesson (the example of
    /// the page's brief) published to the Grade 9 classes, answered by most of the students.
    /// </summary>
    private async Task AddConceptLessonsAsync(CancellationToken cancellationToken)
    {
        var existing = await db.ConceptVideos.Select(v => v.Key).ToListAsync(cancellationToken);
        foreach (var video in ConceptCatalog.NewDefaults(_now).Where(v => !existing.Contains(v.Key)))
        {
            if (video.Key == "computer-vision") video.SummaryArJson = TeachingJson.Write(ComputerVisionSummary);
            db.ConceptVideos.Add(new ConceptVideo
            {
                Id = SeedIds.For("concept-video", video.Key), Key = video.Key, Title = video.Title, VideoUrl = video.VideoUrl, Minutes = video.Minutes,
                Transcript = video.Transcript, IsAvailable = video.IsAvailable, Order = video.Order, SummaryArJson = video.SummaryArJson, UpdatedUtc = _now,
            });
        }
        await db.SaveChangesAsync(cancellationToken);

        var schoolId = SeedIds.For("school", SeedContent.Load().School.School.Key);
        var teacherId = SeedIds.For("teacher", "nour-adel");
        if (!await db.Teachers.AnyAsync(t => t.Id == teacherId, cancellationToken)) return;
        var cv = await db.ConceptVideos.SingleAsync(v => v.Key == "computer-vision", cancellationToken);
        var classes = await db.SchoolClasses.Where(c => c.SchoolId == schoolId && c.Grade == Grade).ToListAsync(cancellationToken);
        if (classes.Count == 0) return;

        var published = _now.AddDays(-3);
        var lesson = new ConceptLesson
        {
            Id = SeedIds.For("concept-lesson", $"{teacherId}/computer-vision"),
            TeacherId = teacherId, SchoolId = schoolId, ConceptVideoId = cv.Id, Subject = SchoolSubject.Physics, Grade = Grade, Language = "ar",
            SummaryJson = TeachingJson.Write(ComputerVisionSummary),
            LinkText = "الكاميرا بتلتقط الضوء بالعدسات والانعكاس، وده نفس اللي بتدرسه في البصريات.", FromAi = true,
            QuestionsJson = TeachingJson.Write(ComputerVisionQuiz.Select(q => new QuizQuestion(q.Q, q.Options, q.Answer, q.Why)).ToList()),
            CreatedUtc = published.AddMinutes(-10), PublishedUtc = published,
        };
        await AddMissingAsync([lesson], cancellationToken);
        await AddMissingAsync(classes.Select(c => new ConceptLessonClass
        {
            Id = SeedIds.For("concept-lesson-class", $"{lesson.Id}/{c.Id}"), LessonId = lesson.Id, ClassId = c.Id,
        }).ToList(), cancellationToken);

        var names = classes.Select(c => c.Name).ToList();
        var students = await db.Students.Where(s => s.SchoolId == schoolId && s.Grade == Grade && s.ClassName != null && names.Contains(s.ClassName)
                && s.User.Status == UserStatus.Active)
            .OrderBy(s => s.User.FullName).Select(s => s.Id).ToListAsync(cancellationToken);
        var checks = new List<ConceptLessonCheck>();
        foreach (var (student, s) in students.Select((x, s) => (x, s)).Where(x => x.s % 3 != 0))
        {
            var answers = ComputerVisionQuiz.Select((q, k) => (s + k) % 4 == 0 ? (q.Answer + 1) % q.Options.Length : q.Answer).ToList();
            checks.Add(new ConceptLessonCheck
            {
                Id = SeedIds.For("concept-lesson-check", $"{lesson.Id}/{student}"),
                LessonId = lesson.Id, StudentId = student, Total = ComputerVisionQuiz.Length, AnswersJson = TeachingJson.Write(answers),
                Correct = answers.Where((a, k) => a == ComputerVisionQuiz[k].Answer).Count(),
                AnsweredUtc = Min(published.AddHours(4 + s * 2), _now.AddHours(-1)),
            });
        }
        await AddMissingAsync(checks, cancellationToken);
    }

    // Notifications ---------------------------------------------------------------------------------

    /// <summary>
    /// A few recent notifications for every demo account: students hear about their mentor, sessions and reviews, mentors
    /// about submitted projects and booked sessions, the admins about sign-ups, reports and date changes.
    /// </summary>
    private async Task AddNotificationsAsync(CancellationToken cancellationToken)
    {
        var rows = new List<Notification>();
        void Add(string key, Guid recipient, NotificationType type, string link, string? extra, string ar, string en, DateTime when, bool read)
        {
            var n = new Notification(recipient, type, link, extra, when, ar, en) { Id = SeedIds.For("notification", key) };
            if (read) n.MarkRead(when.AddHours(3));
            rows.Add(n);
        }

        var assignments = await db.MentorAssignments
            .Where(a => a.EndedUtc == null && db.Students.Any(s => s.Id == a.StudentId && s.SchoolId != null && _schools.Contains(s.SchoolId.Value)))
            .Join(db.Mentors, a => a.MentorId, m => m.Id, (a, m) => new { a.StudentId, a.MentorId, m.FullName, a.StartedUtc })
            .ToListAsync(cancellationToken);
        foreach (var (a, i) in assignments.Select((a, i) => (a, i)))
        {
            Add($"mentor-assigned/{a.StudentId}", a.StudentId, NotificationType.MentorAssigned, "/learner/mentorship", a.FullName,
                $"تم اختيار {a.FullName} مرشدًا لك", $"{a.FullName} is now your mentor", Min(a.StartedUtc, _now.AddHours(-1)), true);
            Add($"welcome/{a.StudentId}", a.StudentId, NotificationType.SystemMessage, "/learner/dashboard", null,
                "أهلاً بك في جونيور هب! ابدأ أول درس اليوم", "Welcome to Junior Hub! Start your first lesson today", Min(a.StartedUtc.AddHours(-2), _now.AddDays(-1)), i % 3 != 0);
        }

        var sessions = await db.MentorSessions
            .Where(s => s.CancelledUtc == null && s.StartsUtc > _now && _mentors.Contains(s.MentorId) && db.Students.Any(st => st.Id == s.StudentId && st.SchoolId != null && _schools.Contains(st.SchoolId.Value)))
            .Join(db.Users, s => s.StudentId, u => u.Id, (s, u) => new { s.Id, s.MentorId, s.StudentId, s.StartsUtc, s.CreatedUtc, u.FullName })
            .ToListAsync(cancellationToken);
        foreach (var (s, i) in sessions.Select((s, i) => (s, i)))
        {
            var at = s.StartsUtc.ToString("ddd d MMM, HH:mm 'UTC'");
            Add($"session-booked/{s.Id}/student", s.StudentId, NotificationType.SessionBooked, "/learner/mentors", at,
                "تم حجز جلستك مع المرشد", "Your mentor session is booked", Min(s.CreatedUtc, _now.AddMinutes(-30)), i % 2 == 0);
            Add($"session-booked/{s.Id}/mentor", s.MentorId, NotificationType.SessionBooked, "/mentor/calendar", s.FullName,
                $"{s.FullName} حجز جلسة معك", $"{s.FullName} booked a session with you", Min(s.CreatedUtc, _now.AddMinutes(-30)), i % 3 == 0);
        }

        var squads = await DemoSquadsAsync(cancellationToken);
        foreach (var (squad, i) in squads.Where(q => q.MonitorId is not null && q.ProjectStatus == ProjectStatus.InReview).Select((q, i) => (q, i)))
            Add($"project-submitted/{squad.Id}", squad.MonitorId!.Value, NotificationType.ProjectSubmitted, $"/mentor/reviews/{squad.Id}", squad.Name,
                $"سكواد {squad.Name} سلّم المشروع للمراجعة", $"{squad.Name} submitted their project for review", _now.AddHours(-20 - i * 3), false);

        var members = (await db.SquadMembers.Select(m => new { m.SquadId, m.StudentId }).ToListAsync(cancellationToken)).ToLookup(m => m.SquadId, m => m.StudentId);
        foreach (var squad in squads.Where(q => q.ProjectStatus == ProjectStatus.Completed && q.CompletedUtc is not null))
            foreach (var student in members[squad.Id])
                Add($"project-reviewed/{squad.Id}/{student}", student, NotificationType.ProjectReviewed, "/learner/internship", squad.Name,
                    $"تمت الموافقة على مشروع {squad.Name}", $"Your project {squad.Name} was approved", squad.CompletedUtc!.Value, true);

        if (await AdminIdsAsync(cancellationToken) is { Count: > 0 } admins)
        {
            var waiting = await db.Users.Where(u => u.Status == UserStatus.PendingApproval && u.Email.EndsWith("@" + TeacherDomain))
                .Select(u => new { u.Id, u.FullName, u.CreatedUtc }).ToListAsync(cancellationToken);
            var reports = await db.MentorReports.Where(r => _mentors.Contains(r.MentorId)).Select(r => new { r.Id, r.CreatedUtc, r.RepliedUtc }).ToListAsync(cancellationToken);
            var dates = await db.SprintDateChangeRequests.Where(r => _mentors.Contains(r.MentorId)).Select(r => new { r.Id, r.CreatedUtc, r.Status }).ToListAsync(cancellationToken);
            foreach (var admin in admins)
            {
                foreach (var w in waiting)
                    Add($"signup/{w.Id}/{admin}", admin, NotificationType.SignupPendingApproval, "/admin/approvals", w.FullName,
                        $"{w.FullName} سجّل كمعلم وينتظر الموافقة", $"{w.FullName} signed up as a teacher and waits for approval", w.CreatedUtc, false);
                foreach (var r in reports)
                    Add($"report/{r.Id}/{admin}", admin, NotificationType.MentorReportSent, "/admin/notifications", null,
                        "بلاغ جديد من أحد المرشدين", "A mentor sent a new report", r.CreatedUtc, r.RepliedUtc is not null);
                foreach (var d in dates)
                    Add($"date-change/{d.Id}/{admin}", admin, NotificationType.SprintDateChangeRequested, "/admin/squads", null,
                        "طلب تغيير موعد نهاية سبرنت", "A monitor asked to move a sprint end date", d.CreatedUtc, d.Status != RequestStatus.Pending);
            }
        }
        await AddMissingAsync(rows, cancellationToken);
    }

    // Helpers ---------------------------------------------------------------------------------------

    private Task<List<Squad>> DemoSquadsAsync(CancellationToken cancellationToken) =>
        db.Squads.AsNoTracking().Where(q => _schools.Contains(q.SchoolId)).OrderBy(q => q.Name).ThenBy(q => q.Id).ToListAsync(cancellationToken);

    private async Task<Guid?> AdminIdAsync(CancellationToken cancellationToken) =>
        (await AdminIdsAsync(cancellationToken)).Cast<Guid?>().FirstOrDefault();

    private Task<List<Guid>> AdminIdsAsync(CancellationToken cancellationToken) =>
        db.Users.Where(u => u.Role == UserRole.Admin && u.Status == UserStatus.Active).OrderBy(u => u.CreatedUtc).Select(u => u.Id).ToListAsync(cancellationToken);

    /// <summary>Adds the rows whose id is not in the database yet.</summary>
    private async Task AddMissingAsync<T>(List<T> rows, CancellationToken cancellationToken) where T : Entity
    {
        if (rows.Count == 0) return;
        var found = new HashSet<Guid>();
        foreach (var chunk in rows.Select(r => r.Id).Chunk(500))
            found.UnionWith(await db.Set<T>().Where(e => chunk.Contains(e.Id)).Select(e => e.Id).ToListAsync(cancellationToken));
        db.Set<T>().AddRange(rows.Where(r => !found.Contains(r.Id)));
        await db.SaveChangesAsync(cancellationToken);
    }

    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
    private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;
}
