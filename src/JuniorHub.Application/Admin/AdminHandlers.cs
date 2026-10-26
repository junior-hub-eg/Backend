using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Auth;
using JuniorHub.Application.Common;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using JuniorHub.Domain.Mentorship;
using JuniorHub.Domain.People;
using JuniorHub.Domain.Tracks;

namespace JuniorHub.Application.Admin;

/// <summary>Data for the admin pages (23 Oct 2026). Reads return the page DTOs; writes load tracked entities.</summary>
public interface IAdminRepository
{
    /// <param name="days">The period the dashboard shows: its daily activity, and active students against the period before.</param>
    Task<AdminOverviewDto> GetOverviewAsync(DateTime nowUtc, int days, CancellationToken cancellationToken);
    Task<AdminReportDto> GetReportAsync(ReportPeriod period, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken);
    Task<IReadOnlyList<AdminStudentDto>> GetStudentsAsync(DateTime nowUtc, CancellationToken cancellationToken);
    Task<AdminStudentDetailDto?> GetStudentAsync(Guid studentId, DateTime nowUtc, CancellationToken cancellationToken);
    Task<IReadOnlyList<AdminSquadDto>> GetSquadsAsync(Guid? squadId, CancellationToken cancellationToken);
    Task<AdminSquadDetailDto?> GetSquadDetailAsync(
    Guid squadId,
    CancellationToken cancellationToken);
    Task<AdminMentorsPageDto> GetMentorsAsync(Guid? mentorId, DateTime nowUtc, CancellationToken cancellationToken);
    Task<AdminTracksPageDto> GetTracksAsync(CancellationToken cancellationToken);

    Task<Student?> FindStudentAsync(Guid studentId, CancellationToken cancellationToken);
    Task<Squad?> FindSquadAsync(Guid squadId, CancellationToken cancellationToken);
    Task<Mentor?> FindMentorAsync(Guid mentorId, CancellationToken cancellationToken);
    Task<Track?> FindTrackAsync(string code, CancellationToken cancellationToken);
    Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken);
    Task<IReadOnlyList<User>> GetAdminsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<AdminApprovalDto>> GetApprovalsAsync(CancellationToken cancellationToken);
    Task<User?> FindUserAsync(Guid userId, CancellationToken cancellationToken);
    Task<bool> IsLearningTrackAsync(Guid studentId, Guid trackId, CancellationToken cancellationToken);
    /// <summary>The mentor's own track, then the ones the admin added.</summary>
    Task<IReadOnlyList<Guid>> GetMentorTrackIdsAsync(Guid mentorId, CancellationToken cancellationToken);
    Task<MentorAssignment?> FindOpenAssignmentAsync(Guid studentId, Guid trackId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AdminAvailableSquadStudentDto>>
    GetAvailableSquadStudentsAsync(
        Guid squadId,
        CancellationToken cancellationToken);

    Task<bool> HasSquadHistoryAsync(
        Guid squadId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AdminMentorStudentDto>> GetMentorStudentsAsync(
    Guid mentorId,
    CancellationToken cancellationToken);
    Task<Track?> FindTrackByIdAsync(
    Guid trackId,
    CancellationToken cancellationToken);

    Task<bool> TrackHasLessonsAsync(
        Guid trackId,
        CancellationToken cancellationToken);

    Task<bool> HasTrackReferencesAsync(
        Guid trackId,
        CancellationToken cancellationToken);

    void Remove(object entity);

    Task<IReadOnlyList<AdminAvailableMentorStudentDto>>
        GetAvailableMentorStudentsAsync(
            Guid trackId,
            CancellationToken cancellationToken);


    void Add(object entity);
}

public static class AdminRules
{
    /// <summary>No activity and no login for this long makes an active account Inactive on the admin pages.</summary>
    public static readonly TimeSpan InactiveAfter = TimeSpan.FromDays(30);

    public static AdminStudentStatus StudentStatus(UserStatus status, DateTime? lastSeenUtc, DateTime createdUtc, DateTime nowUtc)
    {
        if (status != UserStatus.Active) return AdminStudentStatus.Pending;
        var last = lastSeenUtc is { } seen && seen > createdUtc ? seen : createdUtc;
        return nowUtc - last > InactiveAfter ? AdminStudentStatus.Inactive : AdminStudentStatus.Active;
    }

    /// <summary>Change against last week in percent, rounded; null when last week had nobody.</summary>
    public static decimal? ChangePercent(int current, int previous) =>
        previous == 0 ? null : Math.Round((current - previous) * 100m / previous, 0, MidpointRounding.AwayFromZero);

    public static AdminSquadStatus SquadStatus(ProjectStatus project, bool hasSeats, bool revealed) => project switch
    {
        ProjectStatus.Completed => AdminSquadStatus.Completed,
        ProjectStatus.InReview => AdminSquadStatus.InReview,
        _ when hasSeats && !revealed => AdminSquadStatus.Waiting,
        _ => AdminSquadStatus.Active,
    };
}

public static class AdminErrors
{
    public static readonly Error StudentNotFound = new("STUDENT_NOT_FOUND", "We could not find this student.", ErrorType.NotFound);
    public static readonly Error SquadNotFound = new("SQUAD_NOT_FOUND", "We could not find this squad.", ErrorType.NotFound);
    public static readonly Error MentorNotFound = new("MENTOR_NOT_FOUND", "We could not find this mentor.", ErrorType.NotFound);
    public static readonly Error TrackNotFound = new("TRACK_NOT_FOUND", "We could not find this track.", ErrorType.NotFound);
    public static readonly Error MentorNotActive = new("MENTOR_NOT_ACTIVE", "This mentor is not active. Activate them first.", ErrorType.Conflict);
    public static readonly Error MentorNotInStudentTracks = new(
        "MENTOR_NOT_IN_STUDENT_TRACKS", "This mentor teaches a track the student is not learning.", ErrorType.Conflict);
    public static readonly Error StudentAlreadyHasMentor =
    new(
        "STUDENT_ALREADY_HAS_MENTOR",
        "This student already has a current mentor for this track.",
        ErrorType.Conflict);
    public static readonly Error EmailTaken = new("EMAIL_TAKEN", "An account with this email already exists.", ErrorType.Conflict);
    public static readonly Error AccountNotFound = new("ACCOUNT_NOT_FOUND", "We could not find this account.", ErrorType.NotFound);
    public static readonly Error NotTheOwner = new("NOT_THE_OWNER", "Only the main admin can manage admins.", ErrorType.Forbidden);
}

/// <summary>The dashboard for the last 7, 14, 30 or 90 days (7 by default; other values are refused).</summary>
public sealed class GetAdminOverviewHandler(IAdminRepository admin, TimeProvider clock)
{
    public static readonly int[] Periods = [7, 14, 30, 90];

    public async Task<Result<AdminOverviewDto>> HandleAsync(CancellationToken cancellationToken, int? days = null)
    {
        var period = days ?? 7;
        if (!Periods.Contains(period))
            return new Error("INVALID_PERIOD", "Choose 7, 14, 30 or 90 days.", ErrorType.Validation);
        return await admin.GetOverviewAsync(clock.GetUtcNow().UtcDateTime, period, cancellationToken);
    }
}

public sealed class GetAdminStudentsHandler(IAdminRepository admin, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<AdminStudentDto>>> HandleAsync(CancellationToken cancellationToken) =>
        (await admin.GetStudentsAsync(clock.GetUtcNow().UtcDateTime, cancellationToken)).ToList();
}

public sealed class GetAdminStudentHandler(IAdminRepository admin, TimeProvider clock)
{
    public async Task<Result<AdminStudentDetailDto>> HandleAsync(Guid studentId, CancellationToken cancellationToken) =>
        await admin.GetStudentAsync(studentId, clock.GetUtcNow().UtcDateTime, cancellationToken) is { } student
            ? student
            : AdminErrors.StudentNotFound;
}

/// <summary>The admin gives a student another mentor in the mentor's track, as the student could themself.</summary>
public sealed class ChangeStudentMentorHandler(
    IValidator<ChangeStudentMentorRequest> validator, IAdminRepository admin, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<AdminStudentDetailDto>> HandleAsync(Guid studentId, ChangeStudentMentorRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        var student = await admin.FindStudentAsync(studentId, cancellationToken);
        if (student is null) return AdminErrors.StudentNotFound;
        var mentor = await admin.FindMentorAsync(request.MentorId!.Value, cancellationToken);
        if (mentor is null) return AdminErrors.MentorNotFound;
        if (!mentor.IsActive) return AdminErrors.MentorNotActive;
        Guid? trackId = null;
        foreach (var id in await admin.GetMentorTrackIdsAsync(mentor.Id, cancellationToken))
            if (await admin.IsLearningTrackAsync(student.Id, id, cancellationToken)) { trackId = id; break; }
        if (trackId is not { } track) return AdminErrors.MentorNotInStudentTracks;

        var now = clock.GetUtcNow().UtcDateTime;
        var open = await admin.FindOpenAssignmentAsync(student.Id, track, cancellationToken);
        if (open?.MentorId != mentor.Id)
        {
            open?.End(now);
            admin.Add(new MentorAssignment(student.Id, mentor.Id, track, now));
            admin.Add(new ActivityEvent(student.Id, student.SchoolId, ActivityType.MentorChosen, $"Got {mentor.FullName} as mentor", mentor.Id, now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return (await admin.GetStudentAsync(student.Id, now, cancellationToken))!;
    }
}

public sealed class ChangeStudentMentorRequestValidator : AbstractValidator<ChangeStudentMentorRequest>
{
    public ChangeStudentMentorRequestValidator() => RuleFor(x => x.MentorId).NotEmpty().WithMessage("Choose a mentor.");
}

public sealed class GetAdminSquadsHandler(IAdminRepository admin)
{
    public async Task<Result<IReadOnlyList<AdminSquadDto>>> HandleAsync(CancellationToken cancellationToken) =>
        (await admin.GetSquadsAsync(null, cancellationToken)).ToList();
}
public sealed class GetAdminSquadHandler(IAdminRepository admin)
{
    public async Task<Result<AdminSquadDetailDto>> HandleAsync(
        Guid squadId,
        CancellationToken cancellationToken) =>
        await admin.GetSquadDetailAsync(squadId, cancellationToken)
            is { } squad
                ? squad
                : AdminErrors.SquadNotFound;
}

/// <summary>The admin picks the mentor who monitors a squad, for example for a squad left without one.</summary>
public sealed class SetSquadMonitorHandler(IValidator<SetSquadMonitorRequest> validator, IAdminRepository admin, IUnitOfWork unitOfWork)
{
    public async Task<Result<AdminSquadDto>> HandleAsync(Guid squadId, SetSquadMonitorRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        var squad = await admin.FindSquadAsync(squadId, cancellationToken);
        if (squad is null) return AdminErrors.SquadNotFound;
        var mentor = await admin.FindMentorAsync(request.MentorId!.Value, cancellationToken);
        if (mentor is null) return AdminErrors.MentorNotFound;
        if (!mentor.IsActive) return AdminErrors.MentorNotActive;

        squad.MonitorId = mentor.Id;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await admin.GetSquadsAsync(squad.Id, cancellationToken)).Single();
    }
}

public sealed class SetSquadMonitorRequestValidator : AbstractValidator<SetSquadMonitorRequest>
{
    public SetSquadMonitorRequestValidator() => RuleFor(x => x.MentorId).NotEmpty().WithMessage("Choose a mentor.");
}

public sealed class GetAdminMentorsHandler(IAdminRepository admin, TimeProvider clock)
{
    public async Task<Result<AdminMentorsPageDto>> HandleAsync(CancellationToken cancellationToken) =>
        await admin.GetMentorsAsync(null, clock.GetUtcNow().UtcDateTime, cancellationToken);
}

public sealed class GetAdminMentorHandler(IAdminRepository admin, TimeProvider clock)
{
    public async Task<Result<AdminMentorDto>> HandleAsync(Guid mentorId, CancellationToken cancellationToken) =>
        (await admin.GetMentorsAsync(mentorId, clock.GetUtcNow().UtcDateTime, cancellationToken)).Mentors.SingleOrDefault() is { } mentor
            ? mentor
            : AdminErrors.MentorNotFound;
}

/// <summary>The admin adds a mentor with a login account; the mentor signs in with the password the admin chose.</summary>
public sealed class CreateMentorHandler(
    IValidator<CreateMentorRequest> validator, IAdminRepository admin, IPasswordHasher passwordHasher, IUnitOfWork unitOfWork, TimeProvider clock)
{
    /// <summary>The mentor pictures the site has; a new mentor picks one of them.</summary>
    public const string PhotoFolder = "/images/avatars/mentors/";
    public const string DefaultPhotoUrl = PhotoFolder + "man-1.webp";

    public async Task<Result<AdminMentorDto>> HandleAsync(CreateMentorRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        var track = await admin.FindTrackAsync(request.TrackCode!.Trim().ToUpperInvariant(), cancellationToken);
        if (track is null) return AdminErrors.TrackNotFound;
        var email = User.NormalizeEmail(request.Email!);
        if (await admin.EmailExistsAsync(email, cancellationToken)) return AdminErrors.EmailTaken;

        var now = clock.GetUtcNow().UtcDateTime;
        var mentor = new Mentor
        {
            Id = Guid.NewGuid(),
            FullName = request.FullName!.Trim(),
            Title = request.Title!.Trim(),
            TrackId = track.Id,
            PhotoUrl = string.IsNullOrWhiteSpace(request.PhotoUrl) ? DefaultPhotoUrl : request.PhotoUrl.Trim(),
            Rating = 5.0m,
            Languages = "Arabic, English",
            Availability = "",
            Bio = "",
            Skills = "",
            IsActive = true,
        };
        admin.Add(mentor);
        admin.Add(User.CreateMentor(mentor.Id, email, passwordHasher.Hash(request.Password!), mentor.FullName, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return (await admin.GetMentorsAsync(mentor.Id, now, cancellationToken)).Mentors.Single();
    }
}

public sealed class CreateMentorRequestValidator : AbstractValidator<CreateMentorRequest>
{
    public CreateMentorRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Full name is required.").MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().WithMessage("Email is required.").MaximumLength(256).EmailAddress().WithMessage("Enter a valid email address.");
        RuleFor(x => x.Password).StrongPassword();
        RuleFor(x => x.Title).NotEmpty().WithMessage("Title is required.").MaximumLength(100);
        RuleFor(x => x.TrackCode).NotEmpty().WithMessage("Choose a track.");
        RuleFor(x => x.PhotoUrl)
            .Must(p => string.IsNullOrWhiteSpace(p) || (p.StartsWith(CreateMentorHandler.PhotoFolder, StringComparison.Ordinal) && !p.Contains("..")))
            .WithMessage("Choose one of the mentor pictures.");
    }
}

/// <summary>Activates or deactivates a mentor. An inactive mentor is not offered to students and cannot monitor.</summary>
public sealed class UpdateMentorHandler(IValidator<UpdateMentorRequest> validator, IAdminRepository admin, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<AdminMentorDto>> HandleAsync(Guid mentorId, UpdateMentorRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        var mentor = await admin.FindMentorAsync(mentorId, cancellationToken);
        if (mentor is null) return AdminErrors.MentorNotFound;

        mentor.IsActive = request.IsActive!.Value;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await admin.GetMentorsAsync(mentor.Id, clock.GetUtcNow().UtcDateTime, cancellationToken)).Mentors.Single();
    }
}

public sealed class UpdateMentorRequestValidator : AbstractValidator<UpdateMentorRequest>
{
    public UpdateMentorRequestValidator() => RuleFor(x => x.IsActive).NotNull().WithMessage("Say whether the mentor is active.");
}

public sealed class GetAdminTracksHandler(IAdminRepository admin)
{
    public async Task<Result<AdminTracksPageDto>> HandleAsync(CancellationToken cancellationToken) =>
        await admin.GetTracksAsync(cancellationToken);
}

/// <summary>Whether the signed-in admin is the owner, the only one who manages admins.</summary>
internal static class Owner
{
    public static async Task<bool> IsSignedInAsync(ICurrentAdmin current, IUserRepository users, IAdminOwner owner, CancellationToken cancellationToken) =>
        await users.FindByIdAsync(current.Id, cancellationToken) is { Role: UserRole.Admin } me && owner.IsOwner(me.Email);

    public static IReadOnlyList<AdminAccountDto> List(IEnumerable<User> admins, IAdminOwner owner) =>
        admins.Select(a => Dto(a, owner)).OrderByDescending(a => a.IsOwner).ThenBy(a => a.FullName).ToList();

    public static AdminAccountDto Dto(User admin, IAdminOwner owner) =>
        new(admin.Id, admin.FullName, admin.Email, owner.IsOwner(admin.Email), admin.CreatedUtc, admin.LastLoginUtc, admin.CustomRoleId);
}

/// <summary>The admins, owner first. Only the owner sees them.</summary>
public sealed class GetAdminsHandler(ICurrentAdmin current, IUserRepository users, IAdminRepository admin, IAdminOwner owner)
{
    public async Task<Result<IReadOnlyList<AdminAccountDto>>> HandleAsync(CancellationToken cancellationToken)
    {
        if (!await Owner.IsSignedInAsync(current, users, owner, cancellationToken)) return AdminErrors.NotTheOwner;
        return Owner.List(await admin.GetAdminsAsync(cancellationToken), owner).ToList();
    }
}

/// <summary>The owner adds an admin from the admin pages; there is no other way to become an admin.</summary>
public sealed class CreateAdminHandler(
    IValidator<CreateAdminRequest> validator,
    ICurrentAdmin current,
    IUserRepository users,
    IAdminRepository admin,
    IAdminOwner owner,
    IPasswordHasher passwordHasher,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<AdminAccountDto>> HandleAsync(CreateAdminRequest request, CancellationToken cancellationToken)
    {
        if (!await Owner.IsSignedInAsync(current, users, owner, cancellationToken)) return AdminErrors.NotTheOwner;
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        var email = User.NormalizeEmail(request.Email!);
        if (await admin.EmailExistsAsync(email, cancellationToken)) return AdminErrors.EmailTaken;

        var account = User.CreateAdmin(Guid.NewGuid(), email, passwordHasher.Hash(request.Password!), request.FullName!.Trim(), clock.GetUtcNow().UtcDateTime);
        users.Add(account);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Owner.Dto(account, owner);
    }
}

public sealed class CreateAdminRequestValidator : AbstractValidator<CreateAdminRequest>
{
    public CreateAdminRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Full name is required.").MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().WithMessage("Email is required.").MaximumLength(256).EmailAddress().WithMessage("Enter a valid email address.");
        RuleFor(x => x.Password).StrongPassword();
    }
}

/// <summary>Mentors and teachers who signed up and wait for approval, oldest first.</summary>
public sealed class GetApprovalsHandler(IAdminRepository admin)
{
    public async Task<Result<IReadOnlyList<AdminApprovalDto>>> HandleAsync(CancellationToken cancellationToken) =>
        (await admin.GetApprovalsAsync(cancellationToken)).ToList();
}

/// <summary>
/// The admin accepts a sign-up: the account becomes active and a mentor is shown to students. The person is emailed.
/// </summary>
public sealed class ApproveSignupHandler(IAdminRepository admin, IEmailSender email, Platform.IPlatformSettings settings, IUnitOfWork unitOfWork)
{
    public async Task<Result<bool>> HandleAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await admin.FindUserAsync(userId, cancellationToken);
        if (user is null || user.Role is not (UserRole.Mentor or UserRole.Teacher)) return AdminErrors.AccountNotFound;

        user.Approve();
        if (user.Role == UserRole.Mentor && await admin.FindMentorAsync(user.Id, cancellationToken) is { } mentor) mentor.IsActive = true;
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if ((await settings.GetAsync(cancellationToken)).EmailNotifications)
            await email.SendAsync(new EmailMessage(user.Email, "Your Junior Hub account is ready",
            $"Hello {user.FullName}, the Junior Hub admin approved your account. You can sign in now."), cancellationToken);
        return true;
    }
}

/// <summary>The admin turns down a sign-up. The account can no longer sign in; the person is emailed with the reason.</summary>
public sealed class RejectSignupHandler(
    IValidator<RejectSignupRequest> validator, IAdminRepository admin, IEmailSender email, Platform.IPlatformSettings settings, IUnitOfWork unitOfWork)
{
    public async Task<Result<bool>> HandleAsync(Guid userId, RejectSignupRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        var user = await admin.FindUserAsync(userId, cancellationToken);
        if (user is null || user.Role is not (UserRole.Mentor or UserRole.Teacher)) return AdminErrors.AccountNotFound;

        user.Reject();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var reason = string.IsNullOrWhiteSpace(request.Reason) ? "" : $" Reason: {request.Reason.Trim()}";
        if ((await settings.GetAsync(cancellationToken)).EmailNotifications)
            await email.SendAsync(new EmailMessage(user.Email, "Your Junior Hub sign-up",
            $"Hello {user.FullName}, the Junior Hub admin did not approve your account.{reason}"), cancellationToken);
        return true;
    }
}

public sealed class RejectSignupRequestValidator : AbstractValidator<RejectSignupRequest>
{
    public RejectSignupRequestValidator() => RuleFor(x => x.Reason).MaximumLength(500).WithMessage("The reason is too long.");
}

/// <summary>Reports & Analytics for the last week, month or year.</summary>
public sealed class GetAdminReportHandler(IAdminRepository admin, TimeProvider clock)
{
    public async Task<Result<AdminReportDto>> HandleAsync(string? period, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<ReportPeriod>(period ?? "month", ignoreCase: true, out var p) || !Enum.IsDefined(p))
            return Error.Validation(new Dictionary<string, string[]> { ["period"] = ["Choose week, month or year."] });

        var to = clock.GetUtcNow().UtcDateTime;
        var from = p switch { ReportPeriod.Week => to.AddDays(-7), ReportPeriod.Month => to.AddMonths(-1), _ => to.AddYears(-1) };
        return await admin.GetReportAsync(p, from, to, cancellationToken);
    }
}
