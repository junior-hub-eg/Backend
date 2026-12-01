using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Auth;
using JuniorHub.Application.Auth.Registration;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;

namespace JuniorHub.Application.Teachers;

// The admin watches the teachers as it watches the students and the mentors (27 Oct 2026): every teacher with their classes,
// students, grading and questions. One teacher's own pages are the teacher handlers run for that teacher (admin/teachers/{id}/...).

/// <param name="WeeklyActive">Students of the classes active in the last 7 days.</param>
/// <param name="ToGrade">Submissions of the teacher's assignments not graded yet.</param>
/// <param name="Overdue">Assignments past the due date with submissions not graded yet.</param>
/// <param name="AverageScore">Average graded score in the teacher's assignments, 0 to 100; null before any grade.</param>
public sealed record AdminTeacherDto(
    Guid Id,
    string FullName,
    string Email,
    UserStatus Status,
    Guid SchoolId,
    string SchoolName,
    IReadOnlyList<SchoolSubject> Subjects,
    IReadOnlyList<int> Grades,
    int Classes,
    int Students,
    int WeeklyActive,
    int Assignments,
    int ToGrade,
    int Overdue,
    int OpenQuestions,
    decimal? AverageScore,
    DateTime? LastLoginUtc,
    DateTime CreatedUtc);

public sealed record AdminTeachersStatsDto(int Teachers, int Active, int Students, int ToGrade, int OpenQuestions, decimal? AverageScore);

public sealed record AdminTeachersPageDto(AdminTeachersStatsDto Stats, IReadOnlyList<AdminTeacherDto> Teachers);

public static class AdminTeacherErrors
{
    public static readonly Error NotFound = new("TEACHER_NOT_FOUND", "We could not find this teacher.", ErrorType.NotFound);
}

/// <summary>A teacher's numbers: their school's classes in their grades, and the assignments of their subjects there.</summary>
internal static class AdminTeacherRow
{
    public static async Task<AdminTeacherDto> LoadAsync(ITeachingRepository teaching, Teacher t, DateTime now, CancellationToken ct)
    {
        var classes = await teaching.GetClassesAsync(t.SchoolId, t.GradeList(), ct);
        var facts = await ClassFacts.LoadAsync(teaching, classes, now, ct, t.SubjectList());
        var students = facts.Roster.Select(r => r.StudentId).Distinct().ToList();
        var pending = facts.Submissions.Where(s => !s.IsGraded).ToList();
        var questions = classes.Count == 0 ? [] : await teaching.GetQuestionsAsync(classes.Select(c => c.Id).ToList(), openOnly: true, ct);
        var graded = from a in facts.Assignments
                     join s in facts.Submissions on a.Id equals s.AssignmentId
                     where s.IsGraded
                     select ClassFacts.Percent(s, a);

        return new AdminTeacherDto(
            t.Id, t.User.FullName, t.User.Email, t.User.Status, t.SchoolId, t.School.Name, t.SubjectList(), t.GradeList(),
            classes.Count, students.Count, students.Count(facts.ActiveThisWeek), facts.Assignments.Count, pending.Count,
            facts.Assignments.Count(a => a.DueUtc < now && pending.Any(s => s.AssignmentId == a.Id)), questions.Count,
            ClassFacts.Average(graded), t.User.LastLoginUtc, t.User.CreatedUtc);
    }
}

/// <summary>GET admin/teachers: every teacher with classes, students, grading and questions, and the numbers on top.</summary>
public sealed class GetAdminTeachersHandler(ITeachingRepository teaching, TimeProvider clock)
{
    public async Task<Result<AdminTeachersPageDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var rows = new List<AdminTeacherDto>();
        foreach (var t in await teaching.GetTeachersAsync(cancellationToken))
            rows.Add(await AdminTeacherRow.LoadAsync(teaching, t, now, cancellationToken));

        var active = rows.Where(r => r.Status == UserStatus.Active).ToList();
        var scored = active.Where(r => r.AverageScore is not null).Select(r => r.AverageScore!.Value);
        return new AdminTeachersPageDto(
            new AdminTeachersStatsDto(rows.Count, active.Count, active.Sum(r => r.Students), active.Sum(r => r.ToGrade),
                active.Sum(r => r.OpenQuestions), ClassFacts.Average(scored)),
            rows);
    }
}

/// <summary>GET admin/teachers/{id}: one teacher's row.</summary>
public sealed class GetAdminTeacherHandler(ITeachingRepository teaching, TimeProvider clock)
{
    public async Task<Result<AdminTeacherDto>> HandleAsync(Guid teacherId, CancellationToken cancellationToken) =>
        await teaching.GetTeacherAsync(teacherId, cancellationToken) is { } t
            ? await AdminTeacherRow.LoadAsync(teaching, t, clock.GetUtcNow().UtcDateTime, cancellationToken)
            : AdminTeacherErrors.NotFound;
}

// ---------- The admin manages the teacher accounts (27 Oct 2026) ----------

/// <summary>A teacher account the admin adds: active at once, with the password the admin chose.</summary>
public sealed record CreateTeacherRequest(
    string? FullName, string? Email, string? Password, string? Phone, Guid? SchoolId, IReadOnlyList<SchoolSubject>? Subjects, IReadOnlyList<int>? Grades);

public sealed record UpdateTeacherRequest(string? FullName, Guid? SchoolId, IReadOnlyList<SchoolSubject>? Subjects, IReadOnlyList<int>? Grades);

public sealed record SetTeacherActiveRequest(bool? IsActive);

public sealed record SetTeacherPasswordRequest(string? Password);

public static class AdminTeacherAccountErrors
{
    public static readonly Error HasWork = new("TEACHER_HAS_WORK",
        "This teacher already has assignments, lessons, messages or content. Deactivate the account instead.", ErrorType.Conflict);

    public static readonly Error NotActive = new("TEACHER_NOT_ACTIVE",
        "Only an active teacher can be deactivated, and only a deactivated one activated. Approve a sign-up from Pending Requests.", ErrorType.Conflict);
}

internal static class TeacherRules
{
    public static void Subjects<T>(IRuleBuilder<T, IReadOnlyList<SchoolSubject>?> rule) =>
        rule.Must(s => s is { Count: > 0 } && s.All(Enum.IsDefined)).WithMessage("Choose at least one subject.");

    public static void Grades<T>(IRuleBuilder<T, IReadOnlyList<int>?> rule) =>
        rule.Must(g => g is { Count: > 0 } && g.All(x => x is >= 1 and <= 12)).WithMessage("Choose at least one grade from 1 to 12.");
}

public sealed class CreateTeacherRequestValidator : AbstractValidator<CreateTeacherRequest>
{
    public CreateTeacherRequestValidator()
    {
        RuleFor(x => x.FullName).Must(v => !string.IsNullOrWhiteSpace(v) && v.Trim().Length <= 100).WithMessage("Write the teacher's name, up to 100 characters.");
        RuleFor(x => x.Email).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Email is required.")
            .MaximumLength(256).WithMessage("Email is too long.")
            .EmailAddress().WithMessage("Enter a valid email address.");
        RuleFor(x => x.Password).StrongPassword();
        RuleFor(x => x.Phone).MaximumLength(30);
        RuleFor(x => x.SchoolId).NotNull().WithMessage("Choose the school.");
        TeacherRules.Subjects(RuleFor(x => x.Subjects));
        TeacherRules.Grades(RuleFor(x => x.Grades));
    }
}

public sealed class UpdateTeacherRequestValidator : AbstractValidator<UpdateTeacherRequest>
{
    public UpdateTeacherRequestValidator()
    {
        RuleFor(x => x.FullName).Must(v => !string.IsNullOrWhiteSpace(v) && v.Trim().Length <= 100).WithMessage("Write the teacher's name, up to 100 characters.");
        RuleFor(x => x.SchoolId).NotNull().WithMessage("Choose the school.");
        TeacherRules.Subjects(RuleFor(x => x.Subjects));
        TeacherRules.Grades(RuleFor(x => x.Grades));
    }
}

public sealed class SetTeacherPasswordRequestValidator : AbstractValidator<SetTeacherPasswordRequest>
{
    public SetTeacherPasswordRequestValidator() => RuleFor(x => x.Password).StrongPassword();
}

/// <summary>POST admin/teachers: an active teacher account, as if the teacher had signed up and the admin approved.</summary>
public sealed class CreateTeacherHandler(
    IValidator<CreateTeacherRequest> validator, IUserRepository users, ISignupRepository signup, IPasswordHasher passwordHasher,
    ITeachingRepository teaching, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<AdminTeacherDto>> HandleAsync(CreateTeacherRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        if (!await signup.SchoolExistsAsync(request.SchoolId!.Value, cancellationToken)) return RegistrationErrors.SchoolNotFound;
        if (await users.FindByEmailAsync(request.Email!, cancellationToken) is not null) return RegistrationErrors.EmailTaken;

        var now = clock.GetUtcNow().UtcDateTime;
        var user = User.Register(Guid.NewGuid(), request.Email!, passwordHasher.Hash(request.Password!), request.FullName!.Trim(),
            request.Phone ?? "", now, UserRole.Teacher);
        user.ConfirmEmail();
        user.Approve();
        users.Add(user);
        signup.Add(new Teacher(user.Id, request.SchoolId.Value, request.Subjects!, request.Grades!));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await AdminTeacherRow.LoadAsync(teaching, (await teaching.GetTeacherAsync(user.Id, cancellationToken))!, now, cancellationToken);
    }
}

/// <summary>PUT admin/teachers/{id}: the name, school, subjects and grades.</summary>
public sealed class UpdateTeacherHandler(
    IValidator<UpdateTeacherRequest> validator, ISignupRepository signup, ITeachingRepository teaching, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<AdminTeacherDto>> HandleAsync(Guid teacherId, UpdateTeacherRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        var teacher = await teaching.FindTeacherAsync(teacherId, cancellationToken);
        if (teacher is null) return AdminTeacherErrors.NotFound;
        if (!await signup.SchoolExistsAsync(request.SchoolId!.Value, cancellationToken)) return RegistrationErrors.SchoolNotFound;

        teacher.User.Rename(request.FullName!);
        teacher.Update(request.SchoolId.Value, request.Subjects!, request.Grades!);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await AdminTeacherHandlers.RowAsync(teaching, teacherId, clock, cancellationToken);
    }
}

/// <summary>PATCH admin/teachers/{id}: deactivates (signs the teacher out everywhere) or activates the account again.</summary>
public sealed class SetTeacherActiveHandler(
    ITeachingRepository teaching, IRefreshTokenStore refreshTokens, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<AdminTeacherDto>> HandleAsync(Guid teacherId, SetTeacherActiveRequest request, CancellationToken cancellationToken)
    {
        if (request.IsActive is not { } active)
            return Error.Validation(new Dictionary<string, string[]> { ["isActive"] = ["Say whether the teacher is active."] });
        var teacher = await teaching.FindTeacherAsync(teacherId, cancellationToken);
        if (teacher is null) return AdminTeacherErrors.NotFound;

        var now = clock.GetUtcNow().UtcDateTime;
        if (active)
        {
            if (teacher.User.Status != UserStatus.Suspended) return AdminTeacherAccountErrors.NotActive;
            teacher.User.Reinstate();
        }
        else
        {
            if (teacher.User.Status != UserStatus.Active) return AdminTeacherAccountErrors.NotActive;
            teacher.User.Suspend();
            await refreshTokens.RevokeAllAsync(teacherId, now, cancellationToken);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await AdminTeacherHandlers.RowAsync(teaching, teacherId, clock, cancellationToken);
    }
}

/// <summary>PUT admin/teachers/{id}/password: a new password; the teacher is signed out everywhere.</summary>
public sealed class SetTeacherPasswordHandler(
    IValidator<SetTeacherPasswordRequest> validator, ITeachingRepository teaching, IPasswordHasher passwordHasher,
    IRefreshTokenStore refreshTokens, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(Guid teacherId, SetTeacherPasswordRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        var teacher = await teaching.FindTeacherAsync(teacherId, cancellationToken);
        if (teacher is null) return AdminTeacherErrors.NotFound;
        if (!teacher.User.IsActive) return AdminTeacherAccountErrors.NotActive;

        var now = clock.GetUtcNow().UtcDateTime;
        teacher.User.ChangePassword(passwordHasher.Hash(request.Password!));
        teacher.User.MarkPasswordChanged(now);
        await refreshTokens.RevokeAllAsync(teacherId, now, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

/// <summary>DELETE admin/teachers/{id}: only a teacher with no work yet (added by mistake); otherwise deactivate them.</summary>
public sealed class DeleteTeacherHandler(ITeachingRepository teaching, IUnitOfWork unitOfWork)
{
    public async Task<Result<bool>> HandleAsync(Guid teacherId, CancellationToken cancellationToken)
    {
        if (await teaching.GetTeacherAsync(teacherId, cancellationToken) is null) return AdminTeacherErrors.NotFound;
        if (await teaching.TeacherHasWorkAsync(teacherId, cancellationToken)) return AdminTeacherAccountErrors.HasWork;

        await teaching.RemoveTeacherAsync(teacherId, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

internal static class AdminTeacherHandlers
{
    public static async Task<AdminTeacherDto> RowAsync(ITeachingRepository teaching, Guid teacherId, TimeProvider clock, CancellationToken ct) =>
        await AdminTeacherRow.LoadAsync(teaching, (await teaching.GetTeacherAsync(teacherId, ct))!, clock.GetUtcNow().UtcDateTime, ct);
}
