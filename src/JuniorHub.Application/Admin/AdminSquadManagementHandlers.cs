using System.Globalization;
using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Interns;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Application.Admin;

internal static class AdminSquadManagementErrors
{
    public static readonly Error SchoolNotFound =
        new("SCHOOL_NOT_FOUND", "No school is configured.", ErrorType.NotFound);

    public static readonly Error SquadNameTaken =
        new("SQUAD_NAME_TAKEN", "A squad with this name already exists in the school.", ErrorType.Conflict);

    public static readonly Error InvalidSeats =
        new("INVALID_SEATS", "Seats must use a format such as Frontend:2,Backend:1.", ErrorType.Validation);

    public static readonly Error InvalidMonitor =
        new("INVALID_MONITOR", "The selected monitor is not active or does not exist.", ErrorType.Conflict);

    public static readonly Error SquadCannotBeDeleted =
        new("SQUAD_HAS_HISTORY", "This squad has members or project history and cannot be deleted.", ErrorType.Conflict);

    public static readonly Error SquadNotEditable =
        new("SQUAD_STRUCTURE_LOCKED", "The level and seats cannot be changed after the project has started its review or is completed.", ErrorType.Conflict);

    public static readonly Error SeatsDoNotFitMembers =
        new("SEATS_DO_NOT_FIT_MEMBERS", "The new seat configuration does not fit the current squad members.", ErrorType.Conflict);

    public static readonly Error StudentAlreadyAssigned =
        new("STUDENT_ALREADY_ASSIGNED", "This student already belongs to a squad.", ErrorType.Conflict);

    public static readonly Error StudentNotInSquad =
        new("STUDENT_NOT_IN_SQUAD", "This student is not a current member of this squad.", ErrorType.Conflict);

    public static readonly Error StudentSchoolMismatch =
        new("STUDENT_SCHOOL_MISMATCH", "The student and squad must belong to the same school.", ErrorType.Conflict);

    public static readonly Error SquadNotOpen =
        new("SQUAD_NOT_OPEN", "Students can only be added to a squad whose project is in progress.", ErrorType.Conflict);

    public static readonly Error RoleNotStudentTrack =
        new("ROLE_NOT_STUDENT_TRACK", "A student joins a squad in the role of their own track.", ErrorType.Conflict);

    public static readonly Error RoleHasNoSeat =
        new("ROLE_HAS_NO_SEAT", "This squad has no seat for the selected role.", ErrorType.Conflict);

    public static readonly Error RoleSeatsFull =
        new("ROLE_SEATS_FULL", "All seats for this role have been filled.", ErrorType.Conflict);

    public static readonly Error SquadFull =
        new("SQUAD_FULL", "All seats in this squad have been filled.", ErrorType.Conflict);
}

/// <summary>Seat string parsing and validation for admin squad operations.</summary>
internal static class AdminSquadSeats
{
    public static bool IsValid(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return true;

        var seen = new HashSet<SquadRole>();

        foreach (var part in value.Split(
                     ',',
                     StringSplitOptions.RemoveEmptyEntries |
                     StringSplitOptions.TrimEntries))
        {
            var pair = part.Split(
                ':',
                StringSplitOptions.TrimEntries);

            if (pair.Length != 2)
                return false;

            if (!Enum.TryParse<SquadRole>(
                    pair[0], true, out var role) ||
                !Enum.IsDefined(role) ||
                !string.Equals(
                    pair[0], role.ToString(),
                    StringComparison.OrdinalIgnoreCase))
                return false;

            if (!int.TryParse(
                    pair[1],
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var count) || count <= 0)
                return false;

            if (!seen.Add(role))
                return false;
        }

        return true;
    }

    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "";

        return string.Join(",",
            value.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries |
                    StringSplitOptions.TrimEntries)
                .Select(part =>
                {
                    var pair = part.Split(':', StringSplitOptions.TrimEntries);

                    Enum.TryParse<SquadRole>(pair[0], true, out var role);
                    var count = int.Parse(
                        pair[1], CultureInfo.InvariantCulture);

                    return $"{role}:{count}";
                }));
    }

    public static IReadOnlyDictionary<SquadRole, int> Parse(string? value) =>
        Squad.ParseSeats(value ?? "");

    public static bool CanFit(
        string? seats,
        IReadOnlyList<SquadMember> members)
    {
        var capacities = Parse(seats);

        // An empty Seats string means there is no configured seat limit.
        if (capacities.Count == 0)
            return true;

        if (members.Count > capacities.Values.Sum())
            return false;

        foreach (var member in members)
        {
            if (!capacities.TryGetValue(member.Role, out var capacity))
                return false;

            if (members.Count(m => m.Role == member.Role) > capacity)
                return false;
        }

        return true;
    }

    public static bool IsFull(
        string? seats,
        IReadOnlyList<SquadMember> members)
    {
        var capacities = Parse(seats);

        return capacities.Count > 0 &&
               capacities.All(pair =>
                   members.Count(m => m.Role == pair.Key) >= pair.Value);
    }
}

public sealed class CreateAdminSquadRequestValidator
    : AbstractValidator<CreateAdminSquadRequest>
{
    public CreateAdminSquadRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(60);

        // With a catalog project, the title and description come from it.
        RuleFor(x => x.ProjectTitle)
            .NotEmpty()
            .MaximumLength(120)
            .When(x => x.ProjectId is null);

        RuleFor(x => x.ProjectDescription)
            .NotEmpty()
            .MaximumLength(1000)
            .When(x => x.ProjectId is null);

        RuleFor(x => x.Level)
            .IsInEnum();

        RuleFor(x => x.Seats)
            .Must(AdminSquadSeats.IsValid)
            .WithMessage("Use a format such as Frontend:2,Backend:1.");

        RuleFor(x => x.MonitorId)
            .Must(id => id is null || id != Guid.Empty)
            .WithMessage("Choose a valid monitor.");
    }
}

public sealed class UpdateAdminSquadRequestValidator
    : AbstractValidator<UpdateAdminSquadRequest>
{
    public UpdateAdminSquadRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(60);

        // With a catalog project, the title and description come from it.
        RuleFor(x => x.ProjectTitle)
            .NotEmpty()
            .MaximumLength(120)
            .When(x => x.ProjectId is null);

        RuleFor(x => x.ProjectDescription)
            .NotEmpty()
            .MaximumLength(1000)
            .When(x => x.ProjectId is null);

        RuleFor(x => x.Level)
            .IsInEnum();

        RuleFor(x => x.Seats)
            .Must(AdminSquadSeats.IsValid)
            .WithMessage("Use a format such as Frontend:2,Backend:1.");

        RuleFor(x => x.MonitorId)
            .Must(id => id is null || id != Guid.Empty)
            .WithMessage("Choose a valid monitor.");
    }
}

public sealed class AddStudentToSquadRequestValidator
    : AbstractValidator<AddStudentToSquadRequest>
{
    public AddStudentToSquadRequestValidator()
    {
        RuleFor(x => x.StudentId)
            .NotEmpty();

        RuleFor(x => x.Role)
            .IsInEnum();
    }
}

/// <summary>Creates a squad in the configured demo school.</summary>
public sealed class CreateAdminSquadHandler(
    IValidator<CreateAdminSquadRequest> validator,
    IAdminRepository admin,
    IInternsRepository interns,
    IProjectsRepository projects,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    Mentorship.IMentorshipRepository mentorship)
{
    public async Task<Result<AdminSquadDto>> HandleAsync(
        CreateAdminSquadRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ProjectId is { } projectId)
        {
            var project = await projects.FindAsync(projectId, cancellationToken);
            if (project is null)
                return AdminProjectErrors.NotFound;

            request = request with
            {
                ProjectTitle = project.Title,
                ProjectDescription = project.Description,
                Level = project.Level,
                Seats = project.Seats
            };
        }

        if (await validator.ValidateToErrorAsync(
                request, cancellationToken) is { } invalid)
            return invalid;

        var schoolId = await interns.GetAnySchoolIdAsync(cancellationToken);

        if (schoolId is null)
            return AdminSquadManagementErrors.SchoolNotFound;

        var name = request.Name!.Trim();
        var existingNames = await interns.GetSquadNamesAsync(
            schoolId.Value, cancellationToken);

        if (existingNames.Any(existing =>
                string.Equals(existing, name, StringComparison.OrdinalIgnoreCase)))
            return AdminSquadManagementErrors.SquadNameTaken;

        if (request.MonitorId is { } monitorId)
        {
            var monitor = await admin.FindMentorAsync(
                monitorId, cancellationToken);

            if (monitor is null || !monitor.IsActive)
                return AdminSquadManagementErrors.InvalidMonitor;
        }

        // Decision of 1 Dec 2026: without a chosen monitor, one is picked at random from the active mentors.
        var chosenMonitor = request.MonitorId;
        if (chosenMonitor is null && await mentorship.GetMentorsAsync(null, cancellationToken) is { Count: > 0 } mentors)
            chosenMonitor = mentors[Random.Shared.Next(mentors.Count)].Id;

        var seats = AdminSquadSeats.Normalize(request.Seats);
        var now = clock.GetUtcNow().UtcDateTime;
        var hasSeats = AdminSquadSeats.Parse(seats).Count > 0;

        var squad = new Squad
        {
            Id = Guid.NewGuid(),
            SchoolId = schoolId.Value,
            Name = name,
            ProjectId = request.ProjectId,
            ProjectTitle = request.ProjectTitle!.Trim(),
            ProjectDescription = request.ProjectDescription!.Trim(),
            Level = request.Level,
            MonitorId = chosenMonitor,
            Seats = seats,
            ProjectStatus = ProjectStatus.InProgress,
            ProjectRevealedUtc = hasSeats ? null : now
        };

        admin.Add(squad);
        // Revealed at once (no seats to fill): the first sprint starts with it, so tasks can be added.
        if (squad.ProjectRevealedUtc is not null)
            interns.Add(Sprint.First(squad.Id, SchoolCalendar.Today(clock)));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return (await admin.GetSquadsAsync(
            squad.Id, cancellationToken)).Single();
    }
}

/// <summary>Updates squad metadata, level, seats and monitor.</summary>
public sealed class UpdateAdminSquadHandler(
    IValidator<UpdateAdminSquadRequest> validator,
    IAdminRepository admin,
    IInternsRepository interns,
    IProjectsRepository projects,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<AdminSquadDto>> HandleAsync(
        Guid squadId,
        UpdateAdminSquadRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ProjectId is { } projectId)
        {
            var project = await projects.FindAsync(projectId, cancellationToken);
            if (project is null)
                return AdminProjectErrors.NotFound;

            request = request with
            {
                ProjectTitle = project.Title,
                ProjectDescription = project.Description,
                Level = project.Level,
                Seats = project.Seats
            };
        }

        if (await validator.ValidateToErrorAsync(
                request, cancellationToken) is { } invalid)
            return invalid;

        var squad = await admin.FindSquadAsync(
            squadId, cancellationToken);

        if (squad is null)
            return AdminErrors.SquadNotFound;

        var name = request.Name!.Trim();

        if (!string.Equals(
                squad.Name, name,
                StringComparison.OrdinalIgnoreCase))
        {
            var existingNames = await interns.GetSquadNamesAsync(
                squad.SchoolId, cancellationToken);

            if (existingNames.Any(existing =>
                    string.Equals(existing, name, StringComparison.OrdinalIgnoreCase)))
                return AdminSquadManagementErrors.SquadNameTaken;
        }

        var seats = AdminSquadSeats.Normalize(request.Seats);
        var currentMembers = await interns.GetCurrentMembersAsync(
            squadId, cancellationToken);

        if (squad.ProjectStatus != ProjectStatus.InProgress &&
            (squad.Level != request.Level ||
             !string.Equals(squad.Seats, seats, StringComparison.Ordinal)))
            return AdminSquadManagementErrors.SquadNotEditable;

        if (ProjectLock.IsLocked(squad) &&
            (request.ProjectId is { } newProject && newProject != squad.ProjectId ||
             !string.Equals(squad.ProjectTitle, request.ProjectTitle!.Trim(), StringComparison.Ordinal) ||
             !string.Equals(squad.ProjectDescription, request.ProjectDescription!.Trim(), StringComparison.Ordinal)))
            return ProjectLock.Locked;

        if (!AdminSquadSeats.CanFit(seats, currentMembers))
            return AdminSquadManagementErrors.SeatsDoNotFitMembers;

        if (request.MonitorId is { } monitorId)
        {
            var monitor = await admin.FindMentorAsync(
                monitorId, cancellationToken);

            if (monitor is null || !monitor.IsActive)
                return AdminSquadManagementErrors.InvalidMonitor;
        }

        squad.Name = name;
        // Without a project the squad keeps the one it has.
        squad.ProjectId = request.ProjectId ?? squad.ProjectId;
        squad.ProjectTitle = request.ProjectTitle!.Trim();
        squad.ProjectDescription = request.ProjectDescription!.Trim();
        squad.Level = request.Level;
        squad.Seats = seats;
        squad.MonitorId = request.MonitorId;

        if (squad.ProjectRevealedUtc is null &&
            (AdminSquadSeats.Parse(seats).Count == 0 ||
             AdminSquadSeats.IsFull(seats, currentMembers)))
        {
            squad.ProjectRevealedUtc =
                clock.GetUtcNow().UtcDateTime;
            interns.Add(Sprint.First(squad.Id, SchoolCalendar.Today(clock)));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return (await admin.GetSquadsAsync(
            squad.Id, cancellationToken)).Single();
    }
}

/// <summary>
/// Deletes only squads that have never acquired member or project history.
/// </summary>
public sealed class DeleteAdminSquadHandler(
    IAdminRepository admin,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<bool>> HandleAsync(
        Guid squadId,
        CancellationToken cancellationToken)
    {
        var squad = await admin.FindSquadAsync(
            squadId, cancellationToken);

        if (squad is null)
            return AdminErrors.SquadNotFound;

        if (await admin.HasSquadHistoryAsync(
                squadId, cancellationToken))
            return AdminSquadManagementErrors.SquadCannotBeDeleted;

        admin.Remove(squad);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return true;
    }
}

/// <summary>Gets the students of the squad's school, and independent students, who have no current squad.</summary>
public sealed class GetAdminSquadAvailableStudentsHandler(
    IAdminRepository admin)
{
    public async Task<Result<IReadOnlyList<AdminAvailableSquadStudentDto>>>
        HandleAsync(Guid squadId, CancellationToken cancellationToken)
    {
        if (await admin.FindSquadAsync(
                squadId, cancellationToken) is null)
            return AdminErrors.SquadNotFound;

        return (await admin.GetAvailableSquadStudentsAsync(
            squadId, cancellationToken)).ToList();
    }
}

/// <summary>Adds an unassigned student to a squad.</summary>
public sealed class AddAdminSquadStudentHandler(
    IValidator<AddStudentToSquadRequest> validator,
    IAdminRepository admin,
    IInternsRepository interns,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<AdminSquadDetailDto>> HandleAsync(
        Guid squadId,
        AddStudentToSquadRequest request,
        CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(
                request, cancellationToken) is { } invalid)
            return invalid;

        var squad = await admin.FindSquadAsync(
            squadId, cancellationToken);

        if (squad is null)
            return AdminErrors.SquadNotFound;

        if (squad.ProjectStatus != ProjectStatus.InProgress)
            return AdminSquadManagementErrors.SquadNotOpen;

        var student = await admin.FindStudentAsync(
            request.StudentId, cancellationToken);

        if (student is null)
            return AdminErrors.StudentNotFound;

        // An independent student (no school) can join any squad, as in matchmaking.
        if (student.SchoolId is { } schoolId && schoolId != squad.SchoolId)
            return AdminSquadManagementErrors.StudentSchoolMismatch;

        var currentMember = await interns.GetCurrentMemberByStudentIdAsync(
            student.Id, cancellationToken);

        if (currentMember is not null)
            return AdminSquadManagementErrors.StudentAlreadyAssigned;

        // A student who learns a track takes that track's seat: a Frontend student joins only as Frontend (26 Oct 2026).
        if (student.ActiveTrackId is { } trackId &&
            await admin.FindTrackByIdAsync(trackId, cancellationToken) is { } track &&
            SquadRoles.ForTrack(track.Code) != request.Role)
            return AdminSquadManagementErrors.RoleNotStudentTrack;

        var members = await interns.GetCurrentMembersAsync(
            squadId, cancellationToken);

        var seats = AdminSquadSeats.Parse(squad.Seats);

        if (seats.Count > 0)
        {
            if (!seats.TryGetValue(request.Role, out var roleCapacity))
                return AdminSquadManagementErrors.RoleHasNoSeat;

            if (members.Count(m => m.Role == request.Role) >= roleCapacity)
                return AdminSquadManagementErrors.RoleSeatsFull;

            if (members.Count >= seats.Values.Sum())
                return AdminSquadManagementErrors.SquadFull;
        }

        var now = clock.GetUtcNow().UtcDateTime;

        var member = new SquadMember
        {
            Id = Guid.NewGuid(),
            SquadId = squadId,
            StudentId = student.Id,
            Role = request.Role,
            JoinedUtc = now
        };

        interns.Add(member);

        var membersAfterAddition = members.Append(member).ToList();

        if (squad.ProjectRevealedUtc is null &&
            (seats.Count == 0 ||
             AdminSquadSeats.IsFull(squad.Seats, membersAfterAddition)))
        {
            // The last seat: reveal the project and start the first sprint, as when a student joins (it was missing).
            squad.ProjectRevealedUtc = now;
            interns.Add(Sprint.First(squadId, SchoolCalendar.Today(clock)));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return (await admin.GetSquadDetailAsync(
            squadId, cancellationToken))!;
    }
}

/// <summary>Ends the student's current membership but preserves its history.</summary>
public sealed class RemoveAdminSquadStudentHandler(
    IAdminRepository admin,
    IInternsRepository interns,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<AdminSquadDetailDto>> HandleAsync(
        Guid squadId,
        Guid studentId,
        CancellationToken cancellationToken)
    {
        var squad = await admin.FindSquadAsync(
            squadId, cancellationToken);

        if (squad is null)
            return AdminErrors.SquadNotFound;

        if (squad.ProjectStatus != ProjectStatus.InProgress)
            return AdminSquadManagementErrors.SquadNotOpen;

        var member = await interns.GetCurrentMemberByStudentIdAsync(
            studentId, cancellationToken);

        if (member is null || member.SquadId != squadId)
            return AdminSquadManagementErrors.StudentNotInSquad;

        member.LeftUtc = clock.GetUtcNow().UtcDateTime;

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return (await admin.GetSquadDetailAsync(
            squadId, cancellationToken))!;
    }
}