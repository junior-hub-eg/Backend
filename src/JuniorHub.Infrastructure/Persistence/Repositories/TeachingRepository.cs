using JuniorHub.Application.Teachers;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;
using JuniorHub.Domain.Teaching;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

/// <summary>Classes, their students and the teacher's content (23 Oct 2026). Simple queries; the counting is done in memory.</summary>
internal sealed class TeachingRepository(JuniorHubDbContext db) : ITeachingRepository
{
    public Task<Teacher?> GetTeacherAsync(Guid teacherId, CancellationToken cancellationToken) =>
        db.Teachers.AsNoTracking().Include(t => t.User).Include(t => t.School).SingleOrDefaultAsync(t => t.Id == teacherId, cancellationToken);

    public Task<Teacher?> FindTeacherAsync(Guid teacherId, CancellationToken cancellationToken) =>
        db.Teachers.Include(t => t.User).Include(t => t.School).SingleOrDefaultAsync(t => t.Id == teacherId, cancellationToken);

    public async Task<bool> TeacherHasWorkAsync(Guid teacherId, CancellationToken cancellationToken) =>
        await db.Assignments.AnyAsync(a => a.TeacherId == teacherId, cancellationToken)
        || await db.LessonPlanItems.AnyAsync(p => p.TeacherId == teacherId, cancellationToken)
        || await db.TeacherEvents.AnyAsync(e => e.TeacherId == teacherId, cancellationToken)
        || await db.ClassChannelMessages.AnyAsync(m => m.SenderId == teacherId, cancellationToken)
        || await db.StudentQuestions.AnyAsync(q => q.AnsweredById == teacherId, cancellationToken)
        || await db.StudentNudges.AnyAsync(n => n.TeacherId == teacherId, cancellationToken)
        || await db.CurriculumUnits.AnyAsync(u => u.TeacherId == teacherId, cancellationToken)
        || await db.GrammarPassages.AnyAsync(p => p.OwnerId == teacherId, cancellationToken)
        || await db.GrammarCorrections.AnyAsync(c => c.TeacherId == teacherId, cancellationToken)
        || await db.DirectMessages.AnyAsync(m => m.SenderId == teacherId || m.RecipientId == teacherId, cancellationToken)
        || await db.ChatMessages.AnyAsync(m => m.SenderId == teacherId, cancellationToken);

    public async Task RemoveTeacherAsync(Guid teacherId, CancellationToken cancellationToken)
    {
        db.ConversationMembers.RemoveRange(await db.ConversationMembers.Where(m => m.UserId == teacherId).ToListAsync(cancellationToken));
        db.Notifications.RemoveRange(await db.Notifications.Where(n => n.RecipientId == teacherId).ToListAsync(cancellationToken));
        db.ReportSchedules.RemoveRange(await db.ReportSchedules.Where(r => r.UserId == teacherId).ToListAsync(cancellationToken));
        db.RefreshTokens.RemoveRange(await db.RefreshTokens.Where(t => t.UserId == teacherId).ToListAsync(cancellationToken));
        db.OneTimeCodes.RemoveRange(await db.OneTimeCodes.Where(c => c.UserId == teacherId).ToListAsync(cancellationToken));
        db.TeacherSettings.RemoveRange(await db.TeacherSettings.Where(s => s.Id == teacherId).ToListAsync(cancellationToken));
        db.Teachers.RemoveRange(await db.Teachers.Where(t => t.Id == teacherId).ToListAsync(cancellationToken));
        db.Users.RemoveRange(await db.Users.Where(u => u.Id == teacherId).ToListAsync(cancellationToken));
    }

    public async Task<IReadOnlyList<Teacher>> GetTeachersAsync(CancellationToken cancellationToken) =>
        await db.Teachers.AsNoTracking().Include(t => t.User).Include(t => t.School)
            .OrderBy(t => t.User.FullName)
            .ToListAsync(cancellationToken);

    public async Task EnsureClassesAsync(Guid schoolId, IReadOnlyCollection<int> grades, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var wanted = await db.Students.AsNoTracking()
            .Where(s => s.SchoolId == schoolId && s.Grade != null && grades.Contains(s.Grade.Value) && s.ClassName != null)
            .Select(s => new { Grade = s.Grade!.Value, Name = s.ClassName! })
            .Distinct()
            .ToListAsync(cancellationToken);
        if (wanted.Count == 0) return;
        var existing = await db.SchoolClasses.AsNoTracking()
            .Where(c => c.SchoolId == schoolId)
            .Select(c => new { c.Grade, c.Name })
            .ToListAsync(cancellationToken);
        var missing = wanted.Where(w => !existing.Any(e => e.Grade == w.Grade && e.Name == w.Name)).ToList();
        if (missing.Count == 0) return;

        var codes = (await db.SchoolClasses.Select(c => c.JoinCode).ToListAsync(cancellationToken)).ToHashSet();
        foreach (var m in missing)
        {
            string code;
            do code = ClassCodes.Random(); while (!codes.Add(code));
            db.SchoolClasses.Add(new SchoolClass(schoolId, m.Grade, m.Name, code, nowUtc));
        }
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two requests created the same class at once; the other one won. Keep its row.
            db.ChangeTracker.Clear();
        }
    }

    public async Task<IReadOnlyList<SchoolClass>> GetClassesAsync(Guid schoolId, IReadOnlyCollection<int> grades, CancellationToken cancellationToken) =>
        await db.SchoolClasses.AsNoTracking()
            .Where(c => c.SchoolId == schoolId && grades.Contains(c.Grade))
            .OrderBy(c => c.Grade).ThenBy(c => c.Name)
            .ToListAsync(cancellationToken);

    public Task<SchoolClass?> FindClassAsync(Guid classId, CancellationToken cancellationToken) =>
        db.SchoolClasses.SingleOrDefaultAsync(c => c.Id == classId, cancellationToken);

    public Task<SchoolClass?> FindClassByCodeAsync(string code, CancellationToken cancellationToken) =>
        db.SchoolClasses.AsNoTracking().SingleOrDefaultAsync(c => c.JoinCode == code, cancellationToken);

    public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken) =>
        db.SchoolClasses.AnyAsync(c => c.JoinCode == code, cancellationToken);

    public async Task<IReadOnlyList<RosterRow>> GetRosterAsync(IReadOnlyCollection<ClassKey> classes, CancellationToken cancellationToken)
    {
        if (classes.Count == 0) return [];
        var classIds = classes.Select(c => c.Id).ToList();
        var schoolIds = classes.Select(c => c.SchoolId).Distinct().ToList();
        var grades = classes.Select(c => c.Grade).Distinct().ToList();

        var memberships = await db.ClassMemberships.AsNoTracking()
            .Where(m => classIds.Contains(m.ClassId))
            .Select(m => new { m.ClassId, m.StudentId, m.Status })
            .ToListAsync(cancellationToken);
        var schoolStudents = await StudentRows(s => s.SchoolId != null && schoolIds.Contains(s.SchoolId.Value) && s.Grade != null && grades.Contains(s.Grade.Value))
            .ToListAsync(cancellationToken);
        var joinedIds = memberships.Where(m => m.Status == ClassMembershipStatus.Active).Select(m => m.StudentId).Distinct().ToList();
        var joined = await StudentRows(s => joinedIds.Contains(s.Id)).ToListAsync(cancellationToken);

        var rows = new List<RosterRow>();
        foreach (var c in classes)
        {
            var removed = memberships.Where(m => m.ClassId == c.Id && m.Status == ClassMembershipStatus.Removed).Select(m => m.StudentId).ToHashSet();
            rows.AddRange(schoolStudents
                .Where(s => s.SchoolId == c.SchoolId && s.Grade == c.Grade && s.ClassName == c.Name && !removed.Contains(s.Id))
                .Select(s => new RosterRow(c.Id, s.Id, s.FullName, s.Email, s.PhotoUrl, s.Gender, JoinedVia.School)));
            var active = memberships.Where(m => m.ClassId == c.Id && m.Status == ClassMembershipStatus.Active).Select(m => m.StudentId).ToHashSet();
            rows.AddRange(joined
                .Where(s => active.Contains(s.Id) && !rows.Any(r => r.ClassId == c.Id && r.StudentId == s.Id))
                .Select(s => new RosterRow(c.Id, s.Id, s.FullName, s.Email, s.PhotoUrl, s.Gender, JoinedVia.Code)));
        }
        return rows;
    }

    private sealed record StudentRow(Guid Id, string FullName, string Email, string? PhotoUrl, Gender? Gender, Guid? SchoolId, int? Grade, string? ClassName);

    /// <summary>
    /// Active students matching the filter. The filter runs on the entity, before the projection: SQL Server cannot
    /// translate a Where on the projected record (the in-memory test database can, which hid it).
    /// </summary>
    private IQueryable<StudentRow> StudentRows(System.Linq.Expressions.Expression<Func<Domain.People.Student, bool>> filter) => db.Students.AsNoTracking()
        .Where(s => s.User.Status == UserStatus.Active || s.User.Status == UserStatus.PendingActivation)
        .Where(filter)
        .Select(s => new StudentRow(s.Id, s.User.FullName, s.User.Email, s.PhotoUrl, s.Gender, s.SchoolId, s.Grade, s.ClassName));

    public async Task<IReadOnlyList<JoinRequestRow>> GetJoinRequestsAsync(IReadOnlyCollection<Guid> classIds, CancellationToken cancellationToken) =>
        await db.ClassMemberships.AsNoTracking()
            .Where(m => classIds.Contains(m.ClassId) && m.Status == ClassMembershipStatus.Pending)
            .Join(db.Students, m => m.StudentId, s => s.Id,
                (m, s) => new JoinRequestRow(m.ClassId, s.Id, s.User.FullName, s.PhotoUrl, s.Gender, m.RequestedUtc))
            .ToListAsync(cancellationToken);

    public Task<ClassMembership?> FindMembershipAsync(Guid classId, Guid studentId, CancellationToken cancellationToken) =>
        db.ClassMemberships.SingleOrDefaultAsync(m => m.ClassId == classId && m.StudentId == studentId, cancellationToken);

    public Task<Student?> GetStudentAsync(Guid studentId, CancellationToken cancellationToken) =>
        db.Students.AsNoTracking().SingleOrDefaultAsync(s => s.Id == studentId, cancellationToken);

    public async Task<IReadOnlyList<(SchoolClass Class, string SchoolName, ClassMembershipStatus Status)>> GetStudentClassesAsync(
        Guid studentId, CancellationToken cancellationToken)
    {
        var student = await GetStudentAsync(studentId, cancellationToken);
        if (student is null) return [];
        if (student is { SchoolId: { } schoolId, Grade: { } grade, ClassName: not null })
            await EnsureClassesAsync(schoolId, [grade], DateTime.UtcNow, cancellationToken);

        var memberships = await db.ClassMemberships.AsNoTracking()
            .Where(m => m.StudentId == studentId)
            .ToListAsync(cancellationToken);
        var classIds = memberships.Select(m => m.ClassId).ToList();
        var classes = await db.SchoolClasses.AsNoTracking()
            .Where(c => classIds.Contains(c.Id)
                || (c.SchoolId == student.SchoolId && c.Grade == student.Grade && c.Name == student.ClassName))
            .ToListAsync(cancellationToken);
        var schoolIds = classes.Select(c => c.SchoolId).Distinct().ToList();
        var schools = await db.Schools.AsNoTracking().Where(s => schoolIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name, cancellationToken);

        var result = new List<(SchoolClass, string, ClassMembershipStatus)>();
        foreach (var c in classes.OrderBy(c => c.Grade).ThenBy(c => c.Name))
        {
            var m = memberships.FirstOrDefault(x => x.ClassId == c.Id);
            var own = c.SchoolId == student.SchoolId && c.Grade == student.Grade && c.Name == student.ClassName;
            var status = m?.Status ?? ClassMembershipStatus.Active; // no row: their own class from the school record
            if (status == ClassMembershipStatus.Removed || (!own && m is null)) continue;
            result.Add((c, schools.GetValueOrDefault(c.SchoolId, ""), own && status != ClassMembershipStatus.Pending ? ClassMembershipStatus.Active : status));
        }
        return result;
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlySet<DateOnly>>> GetActiveDaysAsync(
        IReadOnlyCollection<Guid> studentIds, DateTime sinceUtc, CancellationToken cancellationToken)
    {
        var events = await db.ActivityEvents.AsNoTracking()
            .Where(e => studentIds.Contains(e.StudentId) && e.CreatedUtc >= sinceUtc)
            .Select(e => new { e.StudentId, At = e.CreatedUtc })
            .ToListAsync(cancellationToken);
        var lessons = await db.LessonProgress.AsNoTracking()
            .Where(p => studentIds.Contains(p.StudentId) && p.CompletedUtc >= sinceUtc)
            .Select(p => new { p.StudentId, At = p.CompletedUtc!.Value })
            .ToListAsync(cancellationToken);
        var submissions = await db.AssignmentSubmissions.AsNoTracking()
            .Where(s => studentIds.Contains(s.StudentId) && s.SubmittedUtc >= sinceUtc)
            .Select(s => new { s.StudentId, At = s.SubmittedUtc })
            .ToListAsync(cancellationToken);
        return events.Concat(lessons).Concat(submissions)
            .GroupBy(x => x.StudentId)
            .ToDictionary(g => g.Key, g => (IReadOnlySet<DateOnly>)g.Select(x => DateOnly.FromDateTime(x.At)).ToHashSet());
    }

    public async Task<IReadOnlyDictionary<Guid, DateTime>> GetLastActivityAsync(IReadOnlyCollection<Guid> studentIds, CancellationToken cancellationToken)
    {
        var events = await db.ActivityEvents.AsNoTracking()
            .Where(e => studentIds.Contains(e.StudentId))
            .GroupBy(e => e.StudentId)
            .Select(g => new { StudentId = g.Key, Last = g.Max(e => e.CreatedUtc) })
            .ToListAsync(cancellationToken);
        var logins = await db.Users.AsNoTracking()
            .Where(u => studentIds.Contains(u.Id) && u.LastLoginUtc != null)
            .Select(u => new { StudentId = u.Id, Last = u.LastLoginUtc!.Value })
            .ToListAsync(cancellationToken);
        return events.Concat(logins).GroupBy(x => x.StudentId).ToDictionary(g => g.Key, g => g.Max(x => x.Last));
    }

    public async Task<IReadOnlyList<Assignment>> GetAssignmentsAsync(IReadOnlyCollection<Guid> classIds, CancellationToken cancellationToken) =>
        await db.Assignments.AsNoTracking().Where(a => classIds.Contains(a.ClassId)).ToListAsync(cancellationToken);

    public Task<Assignment?> FindAssignmentAsync(Guid assignmentId, CancellationToken cancellationToken) =>
        db.Assignments.SingleOrDefaultAsync(a => a.Id == assignmentId, cancellationToken);

    public async Task<IReadOnlyList<AssignmentSubmission>> GetSubmissionsAsync(IReadOnlyCollection<Guid> assignmentIds, CancellationToken cancellationToken) =>
        await db.AssignmentSubmissions.AsNoTracking().Where(s => assignmentIds.Contains(s.AssignmentId)).ToListAsync(cancellationToken);

    public Task<AssignmentSubmission?> FindSubmissionAsync(Guid assignmentId, Guid studentId, CancellationToken cancellationToken) =>
        db.AssignmentSubmissions.SingleOrDefaultAsync(s => s.AssignmentId == assignmentId && s.StudentId == studentId, cancellationToken);

    public async Task<IReadOnlyList<LessonPlanItem>> GetPlanAsync(IReadOnlyCollection<Guid> classIds, CancellationToken cancellationToken) =>
        await db.LessonPlanItems.AsNoTracking().Where(p => classIds.Contains(p.ClassId)).ToListAsync(cancellationToken);

    public Task<LessonPlanItem?> FindPlanItemAsync(Guid itemId, CancellationToken cancellationToken) =>
        db.LessonPlanItems.SingleOrDefaultAsync(p => p.Id == itemId, cancellationToken);

    public void Remove(LessonPlanItem item) => db.LessonPlanItems.Remove(item);

    public void RemoveClass(SchoolClass schoolClass) => db.SchoolClasses.Remove(schoolClass);

    public async Task<IReadOnlyList<QuestionRow>> GetQuestionsAsync(IReadOnlyCollection<Guid> classIds, bool openOnly, CancellationToken cancellationToken) =>
        await Rows(db.StudentQuestions.AsNoTracking().Where(q => classIds.Contains(q.ClassId) && (!openOnly || q.AnsweredUtc == null)))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<QuestionRow>> GetStudentQuestionsAsync(Guid studentId, CancellationToken cancellationToken) =>
        await Rows(db.StudentQuestions.AsNoTracking().Where(q => q.StudentId == studentId)).ToListAsync(cancellationToken);

    /// <summary>Filter first, then add the student's name: a filter on the projected record does not translate to SQL.</summary>
    private IQueryable<QuestionRow> Rows(IQueryable<StudentQuestion> questions) => questions
        .Join(db.Users, q => q.StudentId, u => u.Id,
            (q, u) => new QuestionRow(q.Id, q.ClassId, q.StudentId, u.FullName, q.Text, q.CreatedUtc, q.Answer, q.AnsweredUtc));

    public Task<StudentQuestion?> FindQuestionAsync(Guid questionId, CancellationToken cancellationToken) =>
        db.StudentQuestions.SingleOrDefaultAsync(q => q.Id == questionId, cancellationToken);

    public void Add(object entity) => db.Add(entity);
}
