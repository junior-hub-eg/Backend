using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Admin;
using JuniorHub.Application.Common;

namespace JuniorHub.Application.MentorArea;

/// <summary>The squad's seats per role and the students who can still join it.</summary>
/// <param name="Seats">Needed and filled per role; empty when the squad has no seat plan.</param>
/// <param name="Students">Students of the squad's school, and independent students, who are in no squad now, by name.</param>
public sealed record MentorSquadCandidatesDto(IReadOnlyList<AdminSeatDto> Seats, IReadOnlyList<AdminAvailableSquadStudentDto> Students);

/// <summary>
/// "Add students" on the mentor's squad page (26 Oct 2026): the monitor sees the students who are in no squad and the
/// seats still open. Same rules as the admin's squad management; another monitor's squad answers 403 NOT_YOUR_SQUAD.
/// </summary>
public sealed class GetMentorSquadCandidatesHandler(
    ICurrentMentor currentMentor,
    IMentorAreaRepository repo,
    IAdminSquadsRepository squads,
    GetAdminSquadAvailableStudentsHandler available)
{
    public async Task<Result<MentorSquadCandidatesDto>> HandleAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var (exists, monitor) = await repo.GetMonitorAsync(squadId, cancellationToken);
        if (!exists) return MentorAreaErrors.SquadNotFound;
        if (monitor != currentMentor.Id) return MentorAreaErrors.NotYourSquad;

        var students = await available.HandleAsync(squadId, cancellationToken);
        if (!students.IsSuccess) return students.Error!;
        var detail = await squads.GetSquadDetailAsync(squadId, cancellationToken);
        return new MentorSquadCandidatesDto(detail?.Seats ?? [], students.Value!);
    }
}

/// <summary>The monitor adds a student who is in no squad to one of their squads, in a role with an open seat.</summary>
public sealed class AddMentorSquadStudentHandler(
    ICurrentMentor currentMentor,
    IMentorAreaRepository repo,
    AddAdminSquadStudentHandler add)
{
    public async Task<Result<bool>> HandleAsync(Guid squadId, AddStudentToSquadRequest request, CancellationToken cancellationToken)
    {
        var (exists, monitor) = await repo.GetMonitorAsync(squadId, cancellationToken);
        if (!exists) return MentorAreaErrors.SquadNotFound;
        if (monitor != currentMentor.Id) return MentorAreaErrors.NotYourSquad;

        var result = await add.HandleAsync(squadId, request, cancellationToken);
        return result.IsSuccess ? true : result.Error!;
    }
}
