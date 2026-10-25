using JuniorHub.Application.Teachers;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;
using JuniorHub.Domain.Teaching;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>
/// A demo teacher with a full workspace (review notes of 25 Oct 2026): the classes of their grade at the demo school,
/// assignments in each class (one graded, one open, one coming), the students' answers and grades, students' questions
/// and a lesson plan. It signs in with the demo students' password. Only what is missing is added, so it runs on a new
/// database and on one loaded before.
/// </summary>
internal sealed class TeacherWorkspaceSeed(JuniorHubDbContext db, TimeProvider clock)
{
    public const string TeacherEmail = "nour.adel@teachers.juniorhub.demo";
    private const int Grade = 9;

    private static readonly (SchoolSubject Subject, string Title, string Instructions, int DaysFromNow)[] Assignments =
    [
        (SchoolSubject.Math, "Linear equations worksheet", "Solve the 5 equations and show every step.", -5),
        (SchoolSubject.Science, "The water cycle", "Explain the water cycle in your own words with one example.", 3),
        (SchoolSubject.Physics, "Light and lenses", "Describe how a camera lens forms an image.", 10),
    ];

    private static readonly string[] Answers =
    [
        "x = 4, x = -2, x = 7, x = 1, x = 0. I moved the numbers to one side first.",
        "Water evaporates from the sea, makes clouds, then falls as rain and flows back to the sea.",
        "I solved the first three; I was not sure about the last two.",
    ];

    private static readonly string[] Questions =
    [
        "Can we use a calculator in the next quiz?",
        "I did not understand step 2 of the second equation. Can you explain it again?",
    ];

    private static readonly (SchoolSubject Subject, string Title, string Notes)[] Plan =
    [
        (SchoolSubject.Math, "Linear equations: review", "Group work on the worksheet mistakes."),
        (SchoolSubject.Science, "The water cycle", "Short video, then a drawing activity."),
        (SchoolSubject.Physics, "Light and lenses", "Lab: make a pinhole camera."),
    ];

    public async Task FillAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var school = await db.Schools.OrderBy(s => s.CreatedUtc).FirstOrDefaultAsync(cancellationToken);
        if (school is null) return;

        var teacherId = await EnsureTeacherAsync(school.Id, now, cancellationToken);
        if (teacherId is null) return;

        var classes = await EnsureClassesAsync(school.Id, now, cancellationToken);
        if (classes.Count == 0) return;

        var classIds = classes.Select(c => c.Id).ToList();
        if (await db.Assignments.AnyAsync(a => classIds.Contains(a.ClassId), cancellationToken)) return;

        var students = await db.Students.AsNoTracking()
            .Where(s => s.SchoolId == school.Id && s.Grade == Grade && s.ClassName != null)
            .Select(s => new { s.Id, s.ClassName })
            .ToListAsync(cancellationToken);
        var today = DateOnly.FromDateTime(now);
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));

        foreach (var schoolClass in classes)
        {
            var inClass = students.Where(s => s.ClassName == schoolClass.Name).Select(s => s.Id).ToList();
            for (var i = 0; i < Assignments.Length; i++)
            {
                var a = Assignments[i];
                var due = now.Date.AddDays(a.DaysFromNow).AddHours(18);
                var assignment = new Assignment(schoolClass.Id, teacherId.Value, a.Subject, a.Title, a.Instructions, due.AddDays(-7), due, 10, now.AddDays(-8));
                db.Assignments.Add(assignment);
                if (a.DaysFromNow > 7) continue; // not open yet

                // Past due: most answered and graded. Open: about half answered, none graded yet.
                var answering = a.DaysFromNow < 0 ? inClass.Take(Math.Max(1, inClass.Count * 3 / 4)) : inClass.Take(inClass.Count / 2);
                var n = 0;
                foreach (var studentId in answering)
                {
                    var submission = new AssignmentSubmission(assignment.Id, studentId, Answers[n % Answers.Length], due.AddDays(-1).AddHours(-n));
                    if (a.DaysFromNow < 0)
                        submission.Grade(n % 3 == 2 ? 6 : 8 + n % 3, 10, n % 3 == 2 ? "Good start. Finish the last two next time." : "Well done!", due.AddDays(1));
                    db.AssignmentSubmissions.Add(submission);
                    n++;
                }
            }

            for (var q = 0; q < Questions.Length && q < inClass.Count; q++)
            {
                var question = new StudentQuestion(schoolClass.Id, inClass[q], Questions[q], now.AddDays(-q - 1));
                if (q == 0) question.AnswerWith(teacherId.Value, "Yes, a simple calculator is fine.", now.AddDays(-q - 1).AddHours(2));
                db.StudentQuestions.Add(question);
            }

            for (var p = 0; p < Plan.Length; p++)
                db.LessonPlanItems.Add(new LessonPlanItem(schoolClass.Id, teacherId.Value, Plan[p].Subject, monday.AddDays(7 * (p - 1)), Plan[p].Title, Plan[p].Notes));
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The demo teacher, with the demo students' password; null when there is no demo student to copy it from.</summary>
    private async Task<Guid?> EnsureTeacherAsync(Guid schoolId, DateTime now, CancellationToken cancellationToken)
    {
        var email = User.NormalizeEmail(TeacherEmail);
        var existing = await db.Users.Where(u => u.Email == email).Select(u => (Guid?)u.Id).SingleOrDefaultAsync(cancellationToken);
        if (existing is not null) return existing;

        var demoEmail = User.NormalizeEmail(SeedContent.Load().School.DemoStudentEmail);
        var hash = await db.Users.Where(u => u.Email == demoEmail).Select(u => u.PasswordHash).SingleOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(hash)) return null;

        var user = User.Register(SeedIds.For("teacher", "nour-adel"), email, hash, "Nour Adel", "01000000009", now.AddDays(-30), UserRole.Teacher);
        user.ConfirmEmail();
        user.Approve();
        db.Users.Add(user);
        db.Teachers.Add(new Teacher(user.Id, schoolId, [SchoolSubject.Math, SchoolSubject.Science, SchoolSubject.Physics], [Grade]));
        await db.SaveChangesAsync(cancellationToken);
        return user.Id;
    }

    /// <summary>The demo school's Grade 9 classes, made from the students' class names when missing.</summary>
    private async Task<List<SchoolClass>> EnsureClassesAsync(Guid schoolId, DateTime now, CancellationToken cancellationToken)
    {
        var names = await db.Students.AsNoTracking()
            .Where(s => s.SchoolId == schoolId && s.Grade == Grade && s.ClassName != null)
            .Select(s => s.ClassName!).Distinct().ToListAsync(cancellationToken);
        var classes = await db.SchoolClasses.Where(c => c.SchoolId == schoolId && c.Grade == Grade).ToListAsync(cancellationToken);
        var codes = (await db.SchoolClasses.Select(c => c.JoinCode).ToListAsync(cancellationToken)).ToHashSet();
        foreach (var name in names.Where(n => classes.All(c => c.Name != n)).Order())
        {
            string code;
            do code = ClassCodes.Random(); while (!codes.Add(code));
            var created = new SchoolClass(schoolId, Grade, name, code, now);
            db.SchoolClasses.Add(created);
            classes.Add(created);
        }
        await db.SaveChangesAsync(cancellationToken);
        return classes.OrderBy(c => c.Name).ToList();
    }
}
