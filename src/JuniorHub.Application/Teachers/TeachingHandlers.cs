using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;
using JuniorHub.Domain.Teaching;

namespace JuniorHub.Application.Teachers;

public static class TeachingErrors
{
    public static readonly Error ClassNotFound = new("CLASS_NOT_FOUND", "We could not find this class among yours.", ErrorType.NotFound);
    public static readonly Error CodeNotFound = new("CLASS_CODE_NOT_FOUND", "No class has this code. Check it with your teacher.", ErrorType.NotFound);
    public static readonly Error AlreadyInClass = new("ALREADY_IN_CLASS", "You are already in this class.", ErrorType.Conflict);
    public static readonly Error AlreadyAsked = new("ALREADY_ASKED", "You already asked to join. Your teacher will accept you soon.", ErrorType.Conflict);
    public static readonly Error RequestNotFound = new("REQUEST_NOT_FOUND", "This student is not asking to join.", ErrorType.NotFound);
    public static readonly Error StudentNotInClass = new("STUDENT_NOT_IN_CLASS", "This student is not in the class.", ErrorType.NotFound);
    public static readonly Error PlanItemNotFound = new("PLAN_ITEM_NOT_FOUND", "We could not find this lesson in your plans.", ErrorType.NotFound);
    public static readonly Error AssignmentNotFound = new("ASSIGNMENT_NOT_FOUND", "We could not find this assignment.", ErrorType.NotFound);
    public static readonly Error NotSubmitted = new("NOT_SUBMITTED", "This student has not submitted the assignment yet.", ErrorType.Conflict);
    public static readonly Error NotOpenYet = new("ASSIGNMENT_NOT_OPEN", "This assignment is not open yet.", ErrorType.Conflict);
    public static readonly Error ClassExists = new("CLASS_EXISTS", "This grade already has a class with this name.", ErrorType.Conflict);
    public static readonly Error ClassNotEmpty = new("CLASS_NOT_EMPTY",
        "This class has students, assignments or lessons. Only an empty class can be removed.", ErrorType.Conflict);
    public static readonly Error StudentAlreadyInClass = new("STUDENT_ALREADY_IN_CLASS", "This student is already in the class.", ErrorType.Conflict);
    public static readonly Error NoStudentAccount = new("STUDENT_ACCOUNT_NOT_FOUND",
        "No student account uses this email. Send them the invite link instead.", ErrorType.NotFound);
    public static readonly Error InviteNotSent = new("INVITE_NOT_SENT", "We couldn't send the email. Copy the link and send it yourself.", ErrorType.Unavailable);
    public static readonly Error QuestionNotFound = new("QUESTION_NOT_FOUND", "We could not find this question.", ErrorType.NotFound);

    public static Error NotYourSubject(string field) =>
        Error.Validation(new Dictionary<string, string[]> { [field] = ["Choose one of the subjects you teach."] });

    public static Error ScoreTooHigh(int maxPoints) =>
        Error.Validation(new Dictionary<string, string[]> { ["score"] = [$"The score is 0 to {maxPoints}."] });
}

/// <summary>The signed-in teacher and the classes they teach: their school's classes in their grades.</summary>
public sealed record TeacherScope(Teacher Teacher, IReadOnlyList<SchoolClass> Classes)
{
    public SchoolClass? Class(Guid classId) => Classes.FirstOrDefault(c => c.Id == classId);
}

public sealed class TeacherScopeLoader(ICurrentTeacher current, ITeachingRepository teaching, TimeProvider clock)
{
    public async Task<Result<TeacherScope>> LoadAsync(CancellationToken cancellationToken)
    {
        var teacher = await teaching.GetTeacherAsync(current.Id, cancellationToken);
        if (teacher is null) return TeacherErrors.NotFound;
        // A teacher the admin deactivated keeps an access token for a few hours; it no longer opens their pages.
        if (!current.IsAdminView && teacher.User.Status == UserStatus.Suspended) return TeacherErrors.Suspended;
        var grades = teacher.GradeList();
        await teaching.EnsureClassesAsync(teacher.SchoolId, grades, clock.GetUtcNow().UtcDateTime, cancellationToken);
        return new TeacherScope(teacher, await teaching.GetClassesAsync(teacher.SchoolId, grades, cancellationToken));
    }
}

public static class ClassCodes
{
    /// <summary>No 0/O or 1/I, so the code is easy to read out in class.</summary>
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string Random() => string.Concat(Enumerable.Range(0, 6).Select(_ => Alphabet[System.Random.Shared.Next(Alphabet.Length)]));

    public static async Task<string> NewAsync(ITeachingRepository teaching, CancellationToken cancellationToken)
    {
        while (true)
        {
            var code = Random();
            if (!await teaching.CodeExistsAsync(code, cancellationToken)) return code;
        }
    }

    public static string Normalize(string code) => code.Trim().ToUpperInvariant();
}

/// <summary>Numbers about the students of a set of classes: attendance, scores, submissions.</summary>
internal sealed class ClassFacts
{
    public const int AttendanceDays = 14;

    private ClassFacts() { }

    public required DateTime Now { get; init; }
    public required IReadOnlyList<SchoolClass> Classes { get; init; }
    public required IReadOnlyList<RosterRow> Roster { get; init; }
    public required IReadOnlyDictionary<Guid, IReadOnlySet<DateOnly>> ActiveDays { get; init; }
    public required IReadOnlyDictionary<Guid, DateTime> LastActivity { get; init; }
    public required IReadOnlyList<Assignment> Assignments { get; init; }
    public required IReadOnlyList<AssignmentSubmission> Submissions { get; init; }
    public required IReadOnlyList<LessonPlanItem> Plan { get; init; }

    /// <param name="subjects">The teacher's subjects: a class's assignments and plan of other subjects belong to its other teachers.</param>
    public static async Task<ClassFacts> LoadAsync(
        ITeachingRepository teaching, IReadOnlyList<SchoolClass> classes, DateTime now, CancellationToken ct, IReadOnlyCollection<SchoolSubject>? subjects = null)
    {
        var roster = await teaching.GetRosterAsync(classes.Select(ClassKey.Of).ToList(), ct);
        var studentIds = roster.Select(r => r.StudentId).Distinct().ToList();
        var classIds = classes.Select(c => c.Id).ToList();
        var assignments = (await teaching.GetAssignmentsAsync(classIds, ct)).Where(a => subjects is null || subjects.Contains(a.Subject)).ToList();
        return new ClassFacts
        {
            Now = now,
            Classes = classes,
            Roster = roster,
            ActiveDays = await teaching.GetActiveDaysAsync(studentIds, now.Date.AddDays(-(AttendanceDays - 1)), ct),
            LastActivity = await teaching.GetLastActivityAsync(studentIds, ct),
            Assignments = assignments,
            Submissions = await teaching.GetSubmissionsAsync(assignments.Select(a => a.Id).ToList(), ct),
            Plan = (await teaching.GetPlanAsync(classIds, ct)).Where(p => subjects is null || subjects.Contains(p.Subject)).ToList(),
        };
    }

    public IEnumerable<RosterRow> StudentsOf(Guid classId) => Roster.Where(r => r.ClassId == classId);

    public IEnumerable<Assignment> AssignmentsOf(Guid classId) => Assignments.Where(a => a.ClassId == classId);

    public decimal Attendance(Guid studentId) =>
        Round(ActiveDays.TryGetValue(studentId, out var days) ? days.Count * 100m / AttendanceDays : 0);

    public bool ActiveThisWeek(Guid studentId) =>
        ActiveDays.TryGetValue(studentId, out var days) && days.Any(d => d >= DateOnly.FromDateTime(Now).AddDays(-6));

    public static decimal Percent(AssignmentSubmission s, Assignment a) => Round(s.Score!.Value * 100m / a.MaxPoints);

    /// <summary>Graded scores of the student in the class's assignments, as percentages.</summary>
    public IEnumerable<decimal> Grades(Guid classId, Guid? studentId = null) =>
        from a in AssignmentsOf(classId)
        join s in Submissions on a.Id equals s.AssignmentId
        where s.IsGraded && (studentId == null || s.StudentId == studentId)
        select Percent(s, a);

    public decimal? Mastery(Guid classId, Guid studentId) => Average(Grades(classId, studentId));

    public ClassStudentStatus Status(Guid classId, Guid studentId)
    {
        var value = Mastery(classId, studentId) ?? Attendance(studentId);
        return value >= 85 ? ClassStudentStatus.TopQuartile : value >= 60 ? ClassStudentStatus.OnTrack : ClassStudentStatus.NeedsAssistance;
    }

    public AssignmentSubmission? Submission(Guid assignmentId, Guid studentId) =>
        Submissions.FirstOrDefault(s => s.AssignmentId == assignmentId && s.StudentId == studentId);

    public AssignmentDto Assignment(Assignment a)
    {
        var className = Classes.First(c => c.Id == a.ClassId).Name;
        var subs = Submissions.Where(s => s.AssignmentId == a.Id).ToList();
        return new AssignmentDto(a.Id, a.ClassId, className, a.Subject, a.Title, a.Instructions, a.OpenUtc, a.DueUtc, a.MaxPoints,
            StudentsOf(a.ClassId).Count(), subs.Count, subs.Count(s => s.IsGraded), Average(subs.Where(s => s.IsGraded).Select(s => Percent(s, a))));
    }

    public string? CurrentPlan(Guid classId)
    {
        var today = DateOnly.FromDateTime(Now);
        return Plan.Where(p => p.ClassId == classId && p.WeekStart <= today && today < p.WeekStart.AddDays(7))
            .OrderBy(p => p.WeekStart).Select(p => p.Title).FirstOrDefault();
    }

    public static decimal? Average(IEnumerable<decimal> values)
    {
        var list = values.ToList();
        return list.Count == 0 ? null : Round(list.Average());
    }

    public static decimal Round(decimal value) => Math.Round(value, 1, MidpointRounding.AwayFromZero);
}

internal static class StatusOf
{
    public static AssignmentStatus For(Assignment a, AssignmentSubmission? s, DateTime now) => s switch
    {
        { IsGraded: true } => AssignmentStatus.Graded,
        not null when s.SubmittedUtc > a.DueUtc => AssignmentStatus.Late,
        not null => AssignmentStatus.Submitted,
        null when now > a.DueUtc => AssignmentStatus.Missing,
        _ => AssignmentStatus.NotStarted,
    };
}

// ---------- Classes ----------

public sealed class GetTeacherClassesHandler(TeacherScopeLoader scopes, ITeachingRepository teaching, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<TeacherClassDto>>> HandleAsync(CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var classes = scope.Value!.Classes;
        var facts = await ClassFacts.LoadAsync(teaching, classes, clock.GetUtcNow().UtcDateTime, cancellationToken, scope.Value.Teacher.SubjectList());
        var requests = await teaching.GetJoinRequestsAsync(classes.Select(c => c.Id).ToList(), cancellationToken);

        return classes.Select(c =>
        {
            var students = facts.StudentsOf(c.Id).ToList();
            return new TeacherClassDto(
                c.Id, c.Grade, c.Name, students.Count,
                students.Count == 0 ? 0 : ClassFacts.Round(students.Count(s => facts.ActiveThisWeek(s.StudentId)) * 100m / students.Count),
                ClassFacts.Average(facts.Grades(c.Id)), c.JoinCode, c.AutoAccept,
                requests.Count(r => r.ClassId == c.Id),
                facts.AssignmentsOf(c.Id).Count(a => a.DueUtc > facts.Now),
                facts.CurrentPlan(c.Id));
        }).ToList();
    }
}

public sealed class GetTeacherClassHandler(TeacherScopeLoader scopes, ITeachingRepository teaching, TimeProvider clock)
{
    public async Task<Result<TeacherClassDetailDto>> HandleAsync(Guid classId, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        if (scope.Value!.Class(classId) is not { } schoolClass) return TeachingErrors.ClassNotFound;
        return await Detail(teaching, scope.Value.Teacher, schoolClass, clock.GetUtcNow().UtcDateTime, cancellationToken);
    }

    internal static async Task<TeacherClassDetailDto> Detail(
        ITeachingRepository teaching, Teacher teacher, SchoolClass c, DateTime now, CancellationToken cancellationToken)
    {
        var facts = await ClassFacts.LoadAsync(teaching, [c], now, cancellationToken, teacher.SubjectList());
        var requests = await teaching.GetJoinRequestsAsync([c.Id], cancellationToken);

        var students = facts.StudentsOf(c.Id).OrderBy(s => s.FullName).Select(s => new ClassStudentDto(
            s.StudentId, s.FullName, s.Email, s.PhotoUrl, s.Gender, s.JoinedVia,
            facts.Attendance(s.StudentId), facts.Mastery(c.Id, s.StudentId), facts.Status(c.Id, s.StudentId),
            facts.LastActivity.TryGetValue(s.StudentId, out var last) ? last : null)).ToList();

        return new TeacherClassDetailDto(
            c.Id, c.Grade, c.Name, c.JoinCode, c.AutoAccept, teacher.SubjectList(), students,
            requests.OrderBy(r => r.RequestedUtc).Select(r => new JoinRequestDto(r.StudentId, r.FullName, r.PhotoUrl, r.Gender, r.RequestedUtc)).ToList(),
            facts.Plan.OrderBy(p => p.WeekStart).ThenBy(p => p.Title)
                .Select(p => new PlanItemDto(p.Id, p.ClassId, p.Subject, p.WeekStart, p.Title, p.Notes)).ToList(),
            facts.Assignments.OrderByDescending(a => a.DueUtc).Select(facts.Assignment).ToList());
    }
}

/// <summary>Turns auto-accept on or off.</summary>
public sealed class UpdateClassHandler(TeacherScopeLoader scopes, ITeachingRepository teaching, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<TeacherClassDetailDto>> HandleAsync(Guid classId, UpdateClassRequest request, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        if (scope.Value!.Class(classId) is null) return TeachingErrors.ClassNotFound;
        var c = (await teaching.FindClassAsync(classId, cancellationToken))!;
        if (request.AutoAccept is { } autoAccept) c.AutoAccept = autoAccept;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetTeacherClassHandler.Detail(teaching, scope.Value.Teacher, c, clock.GetUtcNow().UtcDateTime, cancellationToken);
    }
}

/// <summary>A new join code; the old one stops working.</summary>
/// <summary>
/// POST teacher/classes: a new class in one of the teacher's grades at their school (26 Oct 2026). Students join it with
/// its code; school students whose record has this class name are in it too.
/// </summary>
public sealed partial class AddClassHandler(TeacherScopeLoader scopes, ITeachingRepository teaching, IUnitOfWork unitOfWork, TimeProvider clock)
{
    [System.Text.RegularExpressions.GeneratedRegex(@"^[\p{L}\p{N}][\p{L}\p{N} \-]{0,9}$")]
    private static partial System.Text.RegularExpressions.Regex ClassName();

    public async Task<Result<TeacherClassDetailDto>> HandleAsync(AddClassRequest request, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var teacher = scope.Value!.Teacher;
        var grades = teacher.GradeList();
        var grade = request.Grade ?? grades.FirstOrDefault();
        if (!grades.Contains(grade))
            return Error.Validation(new Dictionary<string, string[]> { ["grade"] = ["Choose one of the grades you teach."] });
        var name = (request.Name ?? "").Trim().ToUpperInvariant();
        if (!ClassName().IsMatch(name))
            return Error.Validation(new Dictionary<string, string[]> { ["name"] = ["Write the class name (up to 10 letters or digits), for example 9E."] });
        if (scope.Value.Classes.Any(c => c.Grade == grade && string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
            return TeachingErrors.ClassExists;

        var now = clock.GetUtcNow().UtcDateTime;
        var created = new SchoolClass(teacher.SchoolId, grade, name, await ClassCodes.NewAsync(teaching, cancellationToken), now)
        {
            AutoAccept = request.AutoAccept ?? false,
        };
        teaching.Add(created);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetTeacherClassHandler.Detail(teaching, teacher, created, now, cancellationToken);
    }
}

/// <summary>DELETE teacher/classes/{id}: removes a class with no students, assignments or planned lessons (a class added by mistake).</summary>
public sealed class RemoveClassHandler(TeacherScopeLoader scopes, ITeachingRepository teaching, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(Guid classId, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        if (scope.Value!.Class(classId) is null) return TeachingErrors.ClassNotFound;
        var facts = await ClassFacts.LoadAsync(teaching, [scope.Value.Class(classId)!], clock.GetUtcNow().UtcDateTime, cancellationToken);
        var requests = await teaching.GetJoinRequestsAsync([classId], cancellationToken);
        if (facts.Roster.Count > 0 || facts.Assignments.Count > 0 || facts.Plan.Count > 0 || requests.Count > 0) return TeachingErrors.ClassNotEmpty;
        teaching.RemoveClass((await teaching.FindClassAsync(classId, cancellationToken))!);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

internal static class ClassInvites
{
    public static string Link(SiteOptions site, SchoolClass c) => $"{site.FrontendUrl.TrimEnd('/')}/join/{c.JoinCode}";

    public static Error? Email(string? email, out string clean)
    {
        clean = (email ?? "").Trim().ToLowerInvariant();
        return clean.Length is > 3 and <= 200 && System.Net.Mail.MailAddress.TryCreate(clean, out _)
            ? null
            : Error.Validation(new Dictionary<string, string[]> { ["email"] = ["Write a valid email address."] });
    }
}

/// <summary>
/// POST teacher/classes/{id}/students: adds a student account to the class by its email, at once (no request to accept);
/// the student is notified.
/// </summary>
public sealed class AddClassStudentHandler(
    TeacherScopeLoader scopes, ITeachingRepository teaching, Auth.IUserRepository users, IUnitOfWork unitOfWork, TimeProvider clock,
    Platform.NotificationService notifications)
{
    public async Task<Result<TeacherClassDetailDto>> HandleAsync(Guid classId, AddClassStudentRequest request, CancellationToken cancellationToken)
    {
        if (ClassInvites.Email(request.Email, out var email) is { } invalid) return invalid;
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        if (scope.Value!.Class(classId) is null) return TeachingErrors.ClassNotFound;
        var user = await users.FindByEmailAsync(email, cancellationToken);
        if (user is null || user.Role != UserRole.Student || await teaching.GetStudentAsync(user.Id, cancellationToken) is null)
            return TeachingErrors.NoStudentAccount;

        var c = (await teaching.FindClassAsync(classId, cancellationToken))!;
        var roster = await teaching.GetRosterAsync([ClassKey.Of(c)], cancellationToken);
        if (roster.Any(r => r.StudentId == user.Id)) return TeachingErrors.StudentAlreadyInClass;

        var now = clock.GetUtcNow().UtcDateTime;
        var membership = await teaching.FindMembershipAsync(classId, user.Id, cancellationToken);
        if (membership is null) teaching.Add(new ClassMembership(classId, user.Id, ClassMembershipStatus.Active, now));
        else membership.AskAgain(autoAccept: true, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var teacherName = scope.Value.Teacher.User.FullName;
        await notifications.SendAsync(user.Id, NotificationType.TeacherMessage, "/learner/dashboard", c.Name,
            $"{teacherName} أضافك إلى فصل {c.Name}", $"{teacherName} added you to class {c.Name}", cancellationToken);
        return await GetTeacherClassHandler.Detail(teaching, scope.Value.Teacher, c, now, cancellationToken);
    }
}

/// <summary>
/// POST teacher/classes/{id}/invite: emails the class's invite link; a student who already has an account is also
/// notified. The link opens the website's join page with the class code.
/// </summary>
public sealed class SendClassInviteHandler(
    TeacherScopeLoader scopes, Auth.IUserRepository users, IEmailSender email,
    Microsoft.Extensions.Options.IOptions<SiteOptions> site, Platform.NotificationService notifications)
{
    public async Task<Result<ClassInviteSentDto>> HandleAsync(Guid classId, SendClassInviteRequest request, CancellationToken cancellationToken)
    {
        if (ClassInvites.Email(request.Email, out var to) is { } invalid) return invalid;
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        if (scope.Value!.Class(classId) is not { } c) return TeachingErrors.ClassNotFound;

        var link = ClassInvites.Link(site.Value, c);
        var teacher = scope.Value.Teacher.User.FullName;
        var school = scope.Value.Teacher.School.Name;
        var body =
            $"{teacher} يدعوك للانضمام إلى فصل {c.Name} (الصف {c.Grade}) في {school} على Junior Hub.\n" +
            $"افتح الرابط ده وسجّل دخولك بحساب الطالب: {link}\n" +
            $"أو اكتب كود الفصل: {c.JoinCode}\n\n" +
            $"{teacher} invites you to join class {c.Name} (grade {c.Grade}) at {school} on Junior Hub.\n" +
            $"Open this link and sign in with your student account: {link}\n" +
            $"Or enter the class code: {c.JoinCode}";
        try
        {
            await email.SendAsync(new EmailMessage(to, $"دعوة لفصل {c.Name} على Junior Hub", body), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return TeachingErrors.InviteNotSent;
        }

        var user = await users.FindByEmailAsync(to, cancellationToken);
        var hasAccount = user is { Role: UserRole.Student };
        if (hasAccount)
            await notifications.SendAsync(user!.Id, NotificationType.TeacherMessage, $"/join/{c.JoinCode}", c.Name,
                $"{teacher} يدعوك للانضمام إلى فصل {c.Name}", $"{teacher} invites you to join class {c.Name}", cancellationToken);
        return new ClassInviteSentDto(link, to, hasAccount);
    }
}

public sealed class RenewClassCodeHandler(TeacherScopeLoader scopes, ITeachingRepository teaching, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<TeacherClassDetailDto>> HandleAsync(Guid classId, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        if (scope.Value!.Class(classId) is null) return TeachingErrors.ClassNotFound;
        var c = (await teaching.FindClassAsync(classId, cancellationToken))!;
        c.ChangeCode(await ClassCodes.NewAsync(teaching, cancellationToken));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetTeacherClassHandler.Detail(teaching, scope.Value.Teacher, c, clock.GetUtcNow().UtcDateTime, cancellationToken);
    }
}

/// <summary>Accepts or declines a student who asked to join with the code.</summary>
public sealed class DecideJoinRequestHandler(TeacherScopeLoader scopes, ITeachingRepository teaching, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<TeacherClassDetailDto>> HandleAsync(Guid classId, Guid studentId, bool accept, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        if (scope.Value!.Class(classId) is not { } c) return TeachingErrors.ClassNotFound;
        var membership = await teaching.FindMembershipAsync(classId, studentId, cancellationToken);
        if (membership?.Status != ClassMembershipStatus.Pending) return TeachingErrors.RequestNotFound;

        var now = clock.GetUtcNow().UtcDateTime;
        if (accept) membership.Accept(now);
        else membership.Remove(now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetTeacherClassHandler.Detail(teaching, scope.Value.Teacher, c, now, cancellationToken);
    }
}

/// <summary>Takes a student out of the class, a school student too (they stay in the school).</summary>
public sealed class RemoveClassStudentHandler(TeacherScopeLoader scopes, ITeachingRepository teaching, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(Guid classId, Guid studentId, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        if (scope.Value!.Class(classId) is not { } c) return TeachingErrors.ClassNotFound;
        if (!(await teaching.GetRosterAsync([ClassKey.Of(c)], cancellationToken)).Any(r => r.StudentId == studentId)) return TeachingErrors.StudentNotInClass;

        var now = clock.GetUtcNow().UtcDateTime;
        var membership = await teaching.FindMembershipAsync(classId, studentId, cancellationToken);
        if (membership is null) teaching.Add(new ClassMembership(classId, studentId, ClassMembershipStatus.Removed, now));
        else membership.Remove(now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

// ---------- Plan ----------

public sealed class AddPlanItemHandler(
    IValidator<AddPlanItemRequest> validator, TeacherScopeLoader scopes, ITeachingRepository teaching, IUnitOfWork unitOfWork)
{
    public async Task<Result<PlanItemDto>> HandleAsync(Guid classId, AddPlanItemRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        if (scope.Value!.Class(classId) is null) return TeachingErrors.ClassNotFound;
        if (!scope.Value.Teacher.SubjectList().Contains(request.Subject!.Value)) return TeachingErrors.NotYourSubject("subject");

        var item = new LessonPlanItem(classId, scope.Value.Teacher.Id, request.Subject.Value, request.WeekStart!.Value, request.Title!, request.Notes);
        teaching.Add(item);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new PlanItemDto(item.Id, item.ClassId, item.Subject, item.WeekStart, item.Title, item.Notes);
    }
}

public sealed class AddPlanItemRequestValidator : AbstractValidator<AddPlanItemRequest>
{
    public AddPlanItemRequestValidator()
    {
        RuleFor(x => x.WeekStart).NotNull().WithMessage("Choose the week.");
        RuleFor(x => x.Subject).NotNull().WithMessage("Choose the subject.").IsInEnum();
        RuleFor(x => x.Title).NotEmpty().WithMessage("Title is required.").MaximumLength(150).WithMessage("Title is too long.");
        RuleFor(x => x.Notes).MaximumLength(500).WithMessage("The notes are too long.");
    }
}

public sealed class DeletePlanItemHandler(TeacherScopeLoader scopes, ITeachingRepository teaching, IUnitOfWork unitOfWork)
{
    public async Task<Result<bool>> HandleAsync(Guid itemId, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var item = await teaching.FindPlanItemAsync(itemId, cancellationToken);
        if (item is null || scope.Value!.Class(item.ClassId) is null || !scope.Value.Teacher.SubjectList().Contains(item.Subject)) return TeachingErrors.PlanItemNotFound;
        teaching.Remove(item);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

// ---------- Assignments ----------

public sealed class GetTeacherAssignmentsHandler(TeacherScopeLoader scopes, ITeachingRepository teaching, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<AssignmentDto>>> HandleAsync(Guid? classId, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var classes = scope.Value!.Classes.Where(c => classId == null || c.Id == classId).ToList();
        if (classId is not null && classes.Count == 0) return TeachingErrors.ClassNotFound;
        var facts = await ClassFacts.LoadAsync(teaching, classes, clock.GetUtcNow().UtcDateTime, cancellationToken, scope.Value.Teacher.SubjectList());
        return facts.Assignments.OrderByDescending(a => a.DueUtc).Select(facts.Assignment).ToList();
    }
}

public sealed class CreateAssignmentHandler(
    IValidator<CreateAssignmentRequest> validator, TeacherScopeLoader scopes, ITeachingRepository teaching, IUnitOfWork unitOfWork, TimeProvider clock,
    Platform.NotificationService notifications)
{
    public async Task<Result<AssignmentDto>> HandleAsync(CreateAssignmentRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        if (scope.Value!.Class(request.ClassId!.Value) is not { } c) return TeachingErrors.ClassNotFound;
        if (!scope.Value.Teacher.SubjectList().Contains(request.Subject!.Value)) return TeachingErrors.NotYourSubject("subject");

        var now = clock.GetUtcNow().UtcDateTime;
        var open = request.OpenUtc?.ToUniversalTime() ?? now;
        var due = request.DueUtc!.Value.ToUniversalTime();
        if (due <= open) return Error.Validation(new Dictionary<string, string[]> { ["dueUtc"] = ["The due date must be after the open date."] });

        var assignment = new Assignment(c.Id, scope.Value.Teacher.Id, request.Subject.Value, request.Title!, request.Instructions, open, due, request.MaxPoints!.Value, now);
        teaching.Add(assignment);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var facts = await ClassFacts.LoadAsync(teaching, [c], now, cancellationToken);

        // An assignment open now (the dashboard's Quick Assignment) reaches the class at once.
        if (open <= now)
        {
            var teacher = scope.Value.Teacher.User.FullName;
            var dueText = due.ToString("ddd d MMM, HH:mm", System.Globalization.CultureInfo.InvariantCulture);
            await notifications.SendToManyAsync(facts.Roster.Select(r => r.StudentId), NotificationType.AssignmentPublished, "/learner/dashboard", assignment.Title,
                    $"واجب جديد من {teacher}: {assignment.Title} (التسليم {dueText} UTC)", $"New assignment from {teacher}: {assignment.Title} (due {dueText} UTC)",
                    cancellationToken);
        }
        return facts.Assignment(facts.Assignments.Single(a => a.Id == assignment.Id));
    }
}

public sealed class CreateAssignmentRequestValidator : AbstractValidator<CreateAssignmentRequest>
{
    public CreateAssignmentRequestValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty().WithMessage("Choose the class.");
        RuleFor(x => x.Subject).NotNull().WithMessage("Choose the subject.").IsInEnum();
        RuleFor(x => x.Title).NotEmpty().WithMessage("Title is required.").MaximumLength(150).WithMessage("Title is too long.");
        RuleFor(x => x.Instructions).MaximumLength(4000).WithMessage("The instructions are too long.");
        RuleFor(x => x.DueUtc).NotNull().WithMessage("Choose the due date.");
        RuleFor(x => x.MaxPoints).NotNull().WithMessage("Points are required.").InclusiveBetween(1, 1000).WithMessage("Points are 1 to 1000.");
    }
}

public sealed class GetTeacherAssignmentHandler(TeacherScopeLoader scopes, ITeachingRepository teaching, TimeProvider clock)
{
    public async Task<Result<AssignmentDetailDto>> HandleAsync(Guid assignmentId, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var assignment = await teaching.FindAssignmentAsync(assignmentId, cancellationToken);
        if (assignment is null || scope.Value!.Class(assignment.ClassId) is not { } c || !scope.Value.Teacher.SubjectList().Contains(assignment.Subject))
            return TeachingErrors.AssignmentNotFound;
        return await Detail(teaching, c, assignmentId, clock.GetUtcNow().UtcDateTime, cancellationToken);
    }

    internal static async Task<AssignmentDetailDto> Detail(ITeachingRepository teaching, SchoolClass c, Guid assignmentId, DateTime now, CancellationToken ct)
    {
        var facts = await ClassFacts.LoadAsync(teaching, [c], now, ct);
        var a = facts.Assignments.Single(x => x.Id == assignmentId);
        var summary = facts.Assignment(a);
        var students = facts.StudentsOf(c.Id).OrderBy(s => s.FullName).Select(s =>
        {
            var sub = facts.Submission(a.Id, s.StudentId);
            return new AssignmentStudentDto(s.StudentId, s.FullName, s.PhotoUrl, s.Gender, StatusOf.For(a, sub, now),
                sub?.Answer, sub?.SubmittedUtc, sub?.Score, sub?.Feedback);
        }).ToList();
        return new AssignmentDetailDto(a.Id, a.ClassId, c.Name, a.Subject, a.Title, a.Instructions, a.OpenUtc, a.DueUtc, a.MaxPoints,
            summary.Submitted, summary.Graded, summary.AveragePercent, students);
    }
}

/// <summary>Moves the due date, for example "Extend (+24h)".</summary>
public sealed class UpdateAssignmentHandler(TeacherScopeLoader scopes, ITeachingRepository teaching, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<AssignmentDetailDto>> HandleAsync(Guid assignmentId, UpdateAssignmentRequest request, CancellationToken cancellationToken)
    {
        if (request.DueUtc is null) return Error.Validation(new Dictionary<string, string[]> { ["dueUtc"] = ["Choose the due date."] });
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var assignment = await teaching.FindAssignmentAsync(assignmentId, cancellationToken);
        if (assignment is null || scope.Value!.Class(assignment.ClassId) is not { } c || !scope.Value.Teacher.SubjectList().Contains(assignment.Subject))
            return TeachingErrors.AssignmentNotFound;

        assignment.ChangeDue(request.DueUtc.Value.ToUniversalTime());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetTeacherAssignmentHandler.Detail(teaching, c, assignmentId, clock.GetUtcNow().UtcDateTime, cancellationToken);
    }
}

public sealed class GradeSubmissionHandler(TeacherScopeLoader scopes, ITeachingRepository teaching, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<AssignmentDetailDto>> HandleAsync(Guid assignmentId, Guid studentId, GradeRequest request, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var assignment = await teaching.FindAssignmentAsync(assignmentId, cancellationToken);
        if (assignment is null || scope.Value!.Class(assignment.ClassId) is not { } c || !scope.Value.Teacher.SubjectList().Contains(assignment.Subject))
            return TeachingErrors.AssignmentNotFound;
        if (request.Score is not { } score || score < 0 || score > assignment.MaxPoints) return TeachingErrors.ScoreTooHigh(assignment.MaxPoints);
        if (request.Feedback?.Length > 2000)
            return Error.Validation(new Dictionary<string, string[]> { ["feedback"] = ["The feedback is too long."] });
        var submission = await teaching.FindSubmissionAsync(assignmentId, studentId, cancellationToken);
        if (submission is null) return TeachingErrors.NotSubmitted;

        var now = clock.GetUtcNow().UtcDateTime;
        submission.Grade(score, assignment.MaxPoints, request.Feedback, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetTeacherAssignmentHandler.Detail(teaching, c, assignmentId, now, cancellationToken);
    }
}

// ---------- Questions ----------

public sealed class GetTeacherQuestionsHandler(TeacherScopeLoader scopes, ITeachingRepository teaching)
{
    public async Task<Result<IReadOnlyList<ClassQuestionDto>>> HandleAsync(bool openOnly, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var classes = scope.Value!.Classes;
        var rows = await teaching.GetQuestionsAsync(classes.Select(c => c.Id).ToList(), openOnly, cancellationToken);
        return rows.OrderByDescending(q => q.CreatedUtc).Select(q => Questions.Dto(q, classes)).ToList();
    }
}

public sealed class AnswerQuestionHandler(TeacherScopeLoader scopes, ITeachingRepository teaching, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(Guid questionId, AnswerQuestionRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Answer) || request.Answer.Length > 2000)
            return Error.Validation(new Dictionary<string, string[]> { ["answer"] = ["Write an answer (up to 2000 characters)."] });
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var question = await teaching.FindQuestionAsync(questionId, cancellationToken);
        if (question is null || scope.Value!.Class(question.ClassId) is null) return TeachingErrors.QuestionNotFound;

        question.AnswerWith(scope.Value.Teacher.Id, request.Answer, clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

internal static class Questions
{
    public static ClassQuestionDto Dto(QuestionRow q, IEnumerable<SchoolClass> classes) =>
        new(q.Id, q.ClassId, classes.FirstOrDefault(c => c.Id == q.ClassId)?.Name ?? "", q.StudentId, q.StudentName, q.Text, q.CreatedUtc, q.Answer, q.AnsweredUtc);
}

// ---------- Dashboard ----------

public sealed class GetTeacherDashboardHandler(TeacherScopeLoader scopes, ITeachingRepository teaching, TimeProvider clock)
{
    private const int MaxAlerts = 30;
    private const decimal LowScore = 50;

    public async Task<Result<TeacherDashboardDto>> HandleAsync(Guid? classId, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var teacher = scope.Value!.Teacher;
        var allClasses = scope.Value.Classes;
        var classes = allClasses.Where(c => classId == null || c.Id == classId).ToList();
        if (classId is not null && classes.Count == 0) return TeachingErrors.ClassNotFound;

        var now = clock.GetUtcNow().UtcDateTime;
        var subjects = teacher.SubjectList();
        var facts = await ClassFacts.LoadAsync(teaching, classes, now, cancellationToken, subjects);
        var allFacts = classId is null ? facts : await ClassFacts.LoadAsync(teaching, allClasses, now, cancellationToken, subjects);
        var requests = await teaching.GetJoinRequestsAsync(classes.Select(c => c.Id).ToList(), cancellationToken);
        var questions = await teaching.GetQuestionsAsync(classes.Select(c => c.Id).ToList(), openOnly: true, cancellationToken);
        string ClassName(Guid id) => classes.First(c => c.Id == id).Name;

        // Alerts: missed deadlines (last 14 days), low scores, a week without activity, join requests.
        var alerts = new List<TeacherAlertDto>();
        foreach (var a in facts.Assignments.Where(a => a.DueUtc < now && a.DueUtc > now.AddDays(-14)))
            foreach (var s in facts.StudentsOf(a.ClassId).Where(s => facts.Submission(a.Id, s.StudentId) is null))
                alerts.Add(new(TeacherAlertKind.MissedDeadline, s.StudentId, s.FullName, s.PhotoUrl, s.Gender, a.ClassId, ClassName(a.ClassId), a.Title, a.DueUtc, a.Id));
        foreach (var a in facts.Assignments)
            foreach (var sub in facts.Submissions.Where(x => x.AssignmentId == a.Id && x.IsGraded && ClassFacts.Percent(x, a) < LowScore))
                if (facts.StudentsOf(a.ClassId).FirstOrDefault(r => r.StudentId == sub.StudentId) is { } s)
                    alerts.Add(new(TeacherAlertKind.LowScore, s.StudentId, s.FullName, s.PhotoUrl, s.Gender, a.ClassId, ClassName(a.ClassId),
                        $"{a.Title} ({ClassFacts.Percent(sub, a)}%)", sub.GradedUtc, a.Id));
        foreach (var r in requests)
            alerts.Add(new(TeacherAlertKind.JoinRequest, r.StudentId, r.FullName, r.PhotoUrl, r.Gender, r.ClassId, ClassName(r.ClassId), null, r.RequestedUtc, null));
        foreach (var s in facts.Roster.Where(s => !facts.ActiveThisWeek(s.StudentId)))
        {
            DateTime? last = facts.LastActivity.TryGetValue(s.StudentId, out var l) ? l : null;
            alerts.Add(new(TeacherAlertKind.Inactive, s.StudentId, s.FullName, s.PhotoUrl, s.Gender, s.ClassId, ClassName(s.ClassId),
                last?.ToString("yyyy-MM-dd"), last, null));
        }

        var needsFocus = alerts.Where(a => a.Kind != TeacherAlertKind.JoinRequest).Select(a => a.StudentId).Distinct().Count();
        var allGrades = classes.SelectMany(c => facts.Grades(c.Id));

        var stats = new TeacherStatsDto(
            facts.Roster.Select(r => r.StudentId).Distinct().Count(),
            facts.Roster.Select(r => r.StudentId).Distinct().Count(facts.ActiveThisWeek),
            facts.Assignments.Count(a => a.DueUtc >= now && a.DueUtc <= now.AddDays(7)),
            ClassFacts.Average(allGrades),
            facts.Plan.Count,
            needsFocus);

        var progress = classes.Select(c =>
        {
            var students = facts.StudentsOf(c.Id).ToList();
            var dueSoFar = facts.AssignmentsOf(c.Id).Where(a => a.DueUtc <= now).ToList();
            var expected = dueSoFar.Count * students.Count;
            var done = dueSoFar.Sum(a => students.Count(s => facts.Submission(a.Id, s.StudentId) is not null));
            var percent = expected > 0
                ? ClassFacts.Round(done * 100m / expected)
                : students.Count == 0 ? 0 : ClassFacts.Round(students.Average(s => facts.Attendance(s.StudentId)));
            var next = facts.AssignmentsOf(c.Id).Where(a => a.DueUtc > now).OrderBy(a => a.DueUtc).FirstOrDefault();
            return new ClassProgressDto(c.Id, c.Grade, c.Name, students.Count,
                students.Count(s => facts.Status(c.Id, s.StudentId) != ClassStudentStatus.NeedsAssistance),
                percent, next?.Title, next?.DueUtc, facts.CurrentPlan(c.Id));
        }).ToList();

        var hardest = facts.Assignments
            .Select(facts.Assignment)
            .Where(a => a.AveragePercent is not null)
            .OrderBy(a => a.AveragePercent)
            .Take(5)
            .Select(a => new HardAssignmentDto(a.Id, a.Title, a.ClassName, a.AveragePercent!.Value, a.Graded, a.Submitted))
            .ToList();

        var today = DateOnly.FromDateTime(now);
        var weekStart = today.AddDays(-(((int)today.DayOfWeek + 6) % 7)); // Monday
        var schedule = facts.Assignments.Where(a => a.DueUtc >= now && a.DueUtc <= now.AddDays(14))
            .Select(a => new ScheduleItemDto(a.DueUtc, ScheduleKind.Due, a.Title, ClassName(a.ClassId), a.ClassId))
            .Concat(facts.Plan.Where(p => p.WeekStart >= weekStart && p.WeekStart <= today.AddDays(14))
                .Select(p => new ScheduleItemDto(p.WeekStart.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), ScheduleKind.Plan, p.Title, ClassName(p.ClassId), p.ClassId)))
            .OrderBy(s => s.DateUtc)
            .Take(10)
            .ToList();

        return new TeacherDashboardDto(
            new TeacherSummaryDto(Names.FirstName(teacher.User.FullName), teacher.User.FullName, teacher.SubjectList()),
            allClasses.Select(c => new DashboardClassDto(c.Id, c.Name, allFacts.StudentsOf(c.Id).Count())).ToList(),
            stats,
            alerts.OrderBy(a => a.Kind).ThenByDescending(a => a.AtUtc).Take(MaxAlerts).ToList(),
            questions.OrderByDescending(q => q.CreatedUtc).Take(5).Select(q => Questions.Dto(q, classes)).ToList(),
            progress,
            hardest,
            schedule);
    }
}

// ---------- Student side ----------

/// <summary>The classes the student is in or asked to join.</summary>
public sealed class GetStudentClassesHandler(ICurrentStudent current, ITeachingRepository teaching)
{
    public async Task<Result<IReadOnlyList<StudentClassDto>>> HandleAsync(CancellationToken cancellationToken) =>
        (await teaching.GetStudentClassesAsync(current.Id, cancellationToken))
            .Select(x => new StudentClassDto(x.Class.Id, x.Class.Grade, x.Class.Name, x.SchoolName, x.Status)).ToList();
}

/// <summary>A student joins a class with its code: at once when the class auto-accepts, otherwise the teacher accepts.</summary>
public sealed class JoinClassHandler(ICurrentStudent current, ITeachingRepository teaching, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<StudentClassDto>> HandleAsync(JoinClassRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Code))
            return Error.Validation(new Dictionary<string, string[]> { ["code"] = ["Enter the class code."] });
        var c = await teaching.FindClassByCodeAsync(ClassCodes.Normalize(request.Code), cancellationToken);
        if (c is null) return TeachingErrors.CodeNotFound;

        var mine = await teaching.GetStudentClassesAsync(current.Id, cancellationToken);
        var existing = mine.FirstOrDefault(x => x.Class.Id == c.Id);
        if (existing.Class is not null && existing.Status == ClassMembershipStatus.Active) return TeachingErrors.AlreadyInClass;
        if (existing.Class is not null && existing.Status == ClassMembershipStatus.Pending) return TeachingErrors.AlreadyAsked;

        var now = clock.GetUtcNow().UtcDateTime;
        var membership = await teaching.FindMembershipAsync(c.Id, current.Id, cancellationToken);
        if (membership is null)
        {
            membership = new ClassMembership(c.Id, current.Id, c.AutoAccept ? ClassMembershipStatus.Active : ClassMembershipStatus.Pending, now);
            teaching.Add(membership);
        }
        else
        {
            membership.AskAgain(c.AutoAccept, now);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var school = (await teaching.GetStudentClassesAsync(current.Id, cancellationToken)).First(x => x.Class.Id == c.Id).SchoolName;
        return new StudentClassDto(c.Id, c.Grade, c.Name, school, membership.Status);
    }
}

public sealed class GetStudentAssignmentsHandler(ICurrentStudent current, ITeachingRepository teaching, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<StudentAssignmentDto>>> HandleAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var classes = (await teaching.GetStudentClassesAsync(current.Id, cancellationToken))
            .Where(x => x.Status == ClassMembershipStatus.Active).Select(x => x.Class).ToList();
        var assignments = (await teaching.GetAssignmentsAsync(classes.Select(c => c.Id).ToList(), cancellationToken))
            .Where(a => a.OpenUtc <= now).ToList();
        var submissions = (await teaching.GetSubmissionsAsync(assignments.Select(a => a.Id).ToList(), cancellationToken))
            .Where(s => s.StudentId == current.Id).ToList();

        return assignments.OrderBy(a => a.DueUtc).Select(a =>
        {
            var s = submissions.FirstOrDefault(x => x.AssignmentId == a.Id);
            return new StudentAssignmentDto(a.Id, a.ClassId, classes.First(c => c.Id == a.ClassId).Name, a.Subject, a.Title, a.Instructions,
                a.OpenUtc, a.DueUtc, a.MaxPoints, StatusOf.For(a, s, now), s?.Answer, s?.SubmittedUtc, s?.Score, s?.Feedback);
        }).ToList();
    }
}

/// <summary>Submits or changes the answer, until the teacher grades it. After the due date it is marked late.</summary>
public sealed class SubmitAssignmentHandler(
    ICurrentStudent current, ITeachingRepository teaching, IUnitOfWork unitOfWork, TimeProvider clock, TeacherNotifier notifier, ITeacherWorkspaceRepository workspace)
{
    public async Task<Result<bool>> HandleAsync(Guid assignmentId, SubmitAssignmentRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Answer) || request.Answer.Length > 4000)
            return Error.Validation(new Dictionary<string, string[]> { ["answer"] = ["Write your answer (up to 4000 characters)."] });
        var assignment = await teaching.FindAssignmentAsync(assignmentId, cancellationToken);
        var classes = await teaching.GetStudentClassesAsync(current.Id, cancellationToken);
        if (assignment is null || !classes.Any(x => x.Class.Id == assignment.ClassId && x.Status == ClassMembershipStatus.Active))
            return TeachingErrors.AssignmentNotFound;
        var now = clock.GetUtcNow().UtcDateTime;
        if (assignment.OpenUtc > now) return TeachingErrors.NotOpenYet;

        var submission = await teaching.FindSubmissionAsync(assignmentId, current.Id, cancellationToken);
        if (submission is null) teaching.Add(new AssignmentSubmission(assignmentId, current.Id, request.Answer, now));
        else submission.Resubmit(request.Answer, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (submission is null)
        {
            var name = (await workspace.GetUserNamesAsync([current.Id], cancellationToken)).GetValueOrDefault(current.Id) ?? "";
            await notifier.SubmissionAsync(assignment, name, now > assignment.DueUtc, cancellationToken);
        }
        return true;
    }
}

public sealed class GetStudentQuestionsHandler(ICurrentStudent current, ITeachingRepository teaching)
{
    public async Task<Result<IReadOnlyList<ClassQuestionDto>>> HandleAsync(CancellationToken cancellationToken)
    {
        var classes = (await teaching.GetStudentClassesAsync(current.Id, cancellationToken)).Select(x => x.Class).ToList();
        return (await teaching.GetStudentQuestionsAsync(current.Id, cancellationToken))
            .OrderByDescending(q => q.CreatedUtc).Select(q => Questions.Dto(q, classes)).ToList();
    }
}

public sealed class AskQuestionHandler(
    ICurrentStudent current, ITeachingRepository teaching, IUnitOfWork unitOfWork, TimeProvider clock, TeacherNotifier notifier, ITeacherWorkspaceRepository workspace)
{
    public async Task<Result<ClassQuestionDto>> HandleAsync(AskQuestionRequest request, CancellationToken cancellationToken)
    {
        if (request.ClassId is null || string.IsNullOrWhiteSpace(request.Text) || request.Text.Length > 1000)
            return Error.Validation(new Dictionary<string, string[]> { ["text"] = ["Write your question (up to 1000 characters)."] });
        var classes = await teaching.GetStudentClassesAsync(current.Id, cancellationToken);
        var mine = classes.FirstOrDefault(x => x.Class.Id == request.ClassId && x.Status == ClassMembershipStatus.Active);
        if (mine.Class is null) return TeachingErrors.ClassNotFound;

        var question = new StudentQuestion(mine.Class.Id, current.Id, request.Text, clock.GetUtcNow().UtcDateTime);
        teaching.Add(question);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var name = (await workspace.GetUserNamesAsync([current.Id], cancellationToken)).GetValueOrDefault(current.Id) ?? "";
        await notifier.QuestionAsync(mine.Class, name, question.Text, cancellationToken);
        return new ClassQuestionDto(question.Id, mine.Class.Id, mine.Class.Name, current.Id, "", question.Text, question.CreatedUtc, null, null);
    }
}
