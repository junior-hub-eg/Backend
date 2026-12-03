using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Admin;
using JuniorHub.Application.Common;
using JuniorHub.Application.Platform;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Application.Interns;

// ---------- Leave requests (phase D, decisions of 1 Dec 2026) ----------

public sealed record LeaveRequestInput(DateOnly? StartDate, DateOnly? EndDate, string? Reason);
public sealed record DecideLeaveRequest(bool? Approve, string? Note);

/// <param name="Status">Pending, Approved, Rejected or Cancelled.</param>
public sealed record LeaveRequestDto(
    Guid Id, Guid SquadId, string SquadName, Guid StudentId, string StudentName, DateOnly StartDate, DateOnly EndDate, int Days, string Reason,
    string Status, string? DecisionNote, DateTime? DecidedUtc, DateTime CreatedUtc);

public sealed record LeaveRow(LeaveRequest Leave, string SquadName, string StudentName);

public interface ILeaveRepository
{
    void Add(LeaveRequest leave);
    Task<LeaveRequest?> FindAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> OverlapsAsync(Guid studentId, DateOnly start, DateOnly end, CancellationToken cancellationToken);

    /// <summary>Newest first: one student's, the squads of one monitor, or every request (monitorId and studentId null).</summary>
    Task<IReadOnlyList<LeaveRow>> ListAsync(Guid? studentId, Guid? monitorId, CancellationToken cancellationToken);

    /// <summary>The student's tasks still to do in the squad (To Do or In progress), tracked.</summary>
    Task<IReadOnlyList<SquadTask>> GetOpenTasksAsync(Guid squadId, Guid studentId, CancellationToken cancellationToken);
}

public static class LeaveErrors
{
    public static readonly Error NotFound = new("LEAVE_NOT_FOUND", "We could not find this leave request.", ErrorType.NotFound);
    public static readonly Error Overlaps = new("LEAVE_OVERLAPS", "You already asked for leave on some of these days.", ErrorType.Conflict);
    public static readonly Error Decided = new("LEAVE_DECIDED", "This leave request was already answered.", ErrorType.Conflict);

    public static Error Invalid(string field, string message) =>
        Error.Validation(new Dictionary<string, string[]> { [field] = [message] });
}

internal static class LeaveViews
{
    public static LeaveRequestDto From(LeaveRow r) => new(
        r.Leave.Id, r.Leave.SquadId, r.SquadName, r.Leave.StudentId, r.StudentName, r.Leave.StartDate, r.Leave.EndDate, r.Leave.Days,
        r.Leave.Reason, r.Leave.Status.ToString(), r.Leave.DecisionNote, r.Leave.DecidedUtc, r.Leave.CreatedUtc);
}

/// <summary>The student asks for days off, sees their requests and withdraws a pending one. The monitor is told.</summary>
public sealed class StudentLeaveHandler(
    ICurrentStudent currentStudent, IInternsRepository interns, ILeaveRepository leaves, NotificationService notifications,
    AdminNotifier admins, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<LeaveRequestDto>>> ListAsync(CancellationToken cancellationToken) =>
        (await leaves.ListAsync(currentStudent.Id, null, cancellationToken)).Select(LeaveViews.From).ToList();

    public async Task<Result<LeaveRequestDto>> AskAsync(LeaveRequestInput request, CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (squad is null) return InternsErrors.NoSquad;
        var today = SchoolCalendar.Today(clock);
        if (request.StartDate is not { } start || start < today) return LeaveErrors.Invalid("startDate", "Choose today or a later day.");
        if (request.EndDate is not { } end || end < start) return LeaveErrors.Invalid("endDate", "The leave cannot end before it starts.");
        if (end.DayNumber - start.DayNumber + 1 > LeaveRequest.MaxDays) return LeaveErrors.Invalid("endDate", $"A leave is at most {LeaveRequest.MaxDays} days.");
        var reason = request.Reason?.Trim() ?? "";
        if (reason.Length is 0 or > LeaveRequest.ReasonMaxLength)
            return LeaveErrors.Invalid("reason", $"Give the reason in 1 to {LeaveRequest.ReasonMaxLength} characters.");
        if (await leaves.OverlapsAsync(currentStudent.Id, start, end, cancellationToken)) return LeaveErrors.Overlaps;

        var now = clock.GetUtcNow().UtcDateTime;
        var leave = new LeaveRequest(squad.Id, currentStudent.Id, start, end, reason, now);
        leaves.Add(leave);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var name = squad.Members.FirstOrDefault(m => m.StudentId == currentStudent.Id)?.FullName ?? "";
        var ar = $"{name} يطلب إجازة من {start:yyyy-MM-dd} إلى {end:yyyy-MM-dd}: {reason}";
        var en = $"{name} asks for leave from {start:yyyy-MM-dd} to {end:yyyy-MM-dd}: {reason}";
        if (squad.Monitor is { } monitor)
            await notifications.SendAsync(monitor.Id, NotificationType.LeaveRequested, $"/mentor/squads/{squad.Id}", name, ar, en, cancellationToken);
        else
            await admins.NotifyAsync(NotificationType.LeaveRequested, $"/admin/squads/{squad.Id}", name, ar, en, cancellationToken);
        return LeaveViews.From(new LeaveRow(leave, squad.Name, name));
    }

    public async Task<Result<bool>> CancelAsync(Guid id, CancellationToken cancellationToken)
    {
        var leave = await leaves.FindAsync(id, cancellationToken);
        if (leave is null || leave.StudentId != currentStudent.Id) return LeaveErrors.NotFound;
        if (leave.Status != LeaveStatus.Pending) return LeaveErrors.Decided;
        leave.Cancel();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

/// <summary>
/// The squad's monitor (or the admin) answers a leave request. Approved: the student's open tasks due on or after the
/// leave's first day move later by its length, and their reminders are sent again for the new days.
/// </summary>
public sealed class DecideLeaveHandler(
    ICurrentMentor currentMentor, IInternsRepository interns, ILeaveRepository leaves, NotificationService notifications,
    IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<LeaveRequestDto>>> ListAsync(bool asAdmin, CancellationToken cancellationToken) =>
        (await leaves.ListAsync(null, asAdmin ? null : currentMentor.Id, cancellationToken)).Select(LeaveViews.From).ToList();

    public async Task<Result<LeaveRequestDto>> DecideAsync(Guid id, DecideLeaveRequest request, bool asAdmin, CancellationToken cancellationToken)
    {
        if (request.Approve is not { } approve) return LeaveErrors.Invalid("approve", "Say whether you approve the leave.");
        if (request.Note?.Trim() is { Length: > LeaveRequest.NoteMaxLength })
            return LeaveErrors.Invalid("note", $"Keep it under {LeaveRequest.NoteMaxLength} characters.");
        var leave = await leaves.FindAsync(id, cancellationToken);
        if (leave is null) return LeaveErrors.NotFound;
        var squad = await interns.GetSquadByIdAsync(leave.SquadId, cancellationToken);
        if (squad is null || (!asAdmin && squad.Monitor?.Id != currentMentor.Id)) return LeaveErrors.NotFound;
        if (leave.Status != LeaveStatus.Pending) return LeaveErrors.Decided;

        var now = clock.GetUtcNow().UtcDateTime;
        leave.Decide(approve, currentMentor.Id, request.Note, now);
        if (approve)
        {
            foreach (var task in await leaves.GetOpenTasksAsync(leave.SquadId, leave.StudentId, cancellationToken))
                if (task.DueUtc is { } due && DateOnly.FromDateTime(due) >= leave.StartDate) task.PushDeadline(leave.Days, now);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var period = $"{leave.StartDate:yyyy-MM-dd} – {leave.EndDate:yyyy-MM-dd}";
        if (approve)
            await notifications.SendAsync(leave.StudentId, NotificationType.LeaveApproved, "/learner/interns/internship", period,
                $"وافق المشرف على إجازتك ({period})، وأُجّلت مواعيد مهامك {leave.Days} أيام.",
                $"Your leave ({period}) was approved; your task deadlines moved {leave.Days} days later.", cancellationToken);
        else
            await notifications.SendAsync(leave.StudentId, NotificationType.LeaveRejected, "/learner/interns/internship", period,
                $"لم يوافق المشرف على إجازتك ({period}).{(leave.DecisionNote is null ? "" : " " + leave.DecisionNote)}",
                $"Your leave ({period}) was not approved.{(leave.DecisionNote is null ? "" : " " + leave.DecisionNote)}", cancellationToken);

        var name = squad.Members.FirstOrDefault(m => m.StudentId == leave.StudentId)?.FullName ?? "";
        return LeaveViews.From(new LeaveRow(leave, squad.Name, name));
    }
}
