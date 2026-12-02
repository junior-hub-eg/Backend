using JuniorHub.Api.Http;
using JuniorHub.Application.Interns;
using JuniorHub.Application.MentorArea;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Enums;
using JuniorHub.Infrastructure.Auth;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// The mentor area (design "Junior Hub · Mentor", 26 Oct 2026): Overview, My squads, squad detail, the review sheet and
/// the Reviews page. Another monitor's squad answers 403 NOT_YOUR_SQUAD.
/// </summary>
[ApiController]
[Route("api/v1/monitor")]
[Authorize(Roles = "Mentor")]
[AllowWithoutTrack]
public sealed class MentorAreaController : ControllerBase
{
    /// <summary>Everything that needs the mentor today: counts, needs action, this week, squads and recent activity (M1).</summary>
    [HttpGet("overview")]
    [ProducesResponseType<OverviewDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Overview([FromServices] GetMentorOverviewHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>The count on the sidebar's Reviews icon.</summary>
    [HttpGet("badges")]
    [ProducesResponseType<MentorAreaBadgesDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Badges([FromServices] GetMentorAreaBadgesHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>"Search my students and squads…" (at least 2 characters).</summary>
    [HttpGet("search")]
    [ProducesResponseType<MentorAreaSearchDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Search([FromQuery] string? q, [FromServices] SearchMentorAreaHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(q, cancellationToken)).ToActionResult(this);

    /// <summary>The squads the mentor monitors, now (IsCurrent) and before (M2).</summary>
    [HttpGet("squad-list")]
    [ProducesResponseType<IReadOnlyList<SquadRowDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SquadList([FromServices] GetMentorSquadsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>One squad in full: members, project, board, work links, reviews and chat participants (M3).</summary>
    [HttpGet("squads/{id:guid}/detail")]
    [ProducesResponseType<SquadDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Detail(Guid id, [FromServices] GetMentorSquadDetailHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Opens each work link and records whether it is reachable, expired or not reachable.</summary>
    /// <summary>"Add students": the squad's open seats per role and the students who are in no squad.</summary>
    [HttpGet("squads/{id:guid}/candidates")]
    [ProducesResponseType<MentorSquadCandidatesDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SquadCandidates(Guid id, [FromServices] GetMentorSquadCandidatesHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Adds a student who is in no squad, in a role with an open seat.</summary>
    [HttpPost("squads/{id:guid}/students")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> AddSquadStudent(
        Guid id, [FromBody] JuniorHub.Application.Admin.AddStudentToSquadRequest request, [FromServices] AddMentorSquadStudentHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToNoContent(this);

    /// <summary>Write a task for a member of the squad, with a deadline (by default the sprint's last day).</summary>
    [HttpPost("squads/{id:guid}/tasks")]
    public async Task<IActionResult> AddTask(Guid id, [FromBody] MonitorTaskRequest request, [FromServices] AddMonitorTaskHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>Approve a task in Review: Done, with the student's XP.</summary>
    [HttpPost("tasks/{id:guid}/approve")]
    public async Task<IActionResult> ApproveTask(Guid id, [FromServices] ApproveTaskHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Return a task in Review to In progress with what to change.</summary>
    [HttpPost("tasks/{id:guid}/return")]
    public async Task<IActionResult> ReturnTask(Guid id, [FromBody] ReturnTaskRequest request, [FromServices] ReturnTaskHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>Give a late task a new deadline, once.</summary>
    [HttpPost("tasks/{id:guid}/extend")]
    public async Task<IActionResult> ExtendTask(Guid id, [FromBody] ExtendTaskRequest request, [FromServices] ExtendTaskHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>Clear a student's Blocked flag on a task (phase D); the student is told.</summary>
    [HttpPost("tasks/{id:guid}/unblock")]
    public async Task<IActionResult> UnblockTask(Guid id, [FromServices] UnblockTaskHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, asAdmin: false, cancellationToken)).ToNoContent(this);

    /// <summary>The project clock: a segment per sprint, filled by its tasks done (phase F).</summary>
    [HttpGet("squads/{id:guid}/clock")]
    [ProducesResponseType<ProjectClockDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Clock(Guid id, [FromServices] StaffClockHandler handler, CancellationToken cancellationToken) =>
        (await handler.ClockAsync(id, asAdmin: false, cancellationToken)).ToActionResult(this);

    /// <summary>One sprint of the clock: what each member did, its delays and reviews (phase F).</summary>
    [HttpGet("squads/{id:guid}/sprints/{sprintId:guid}")]
    [ProducesResponseType<SprintReportDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SprintReport(Guid id, Guid sprintId, [FromServices] StaffClockHandler handler, CancellationToken cancellationToken) =>
        (await handler.SprintAsync(id, sprintId, asAdmin: false, cancellationToken)).ToActionResult(this);

    /// <summary>The squad's demo video and its members' anonymous peer evaluations, averaged (phase E).</summary>
    [HttpGet("squads/{id:guid}/submission")]
    [ProducesResponseType<SubmissionExtrasDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Submission(Guid id, [FromServices] SubmissionExtrasHandler handler, CancellationToken cancellationToken) =>
        (await handler.GetAsync(id, asAdmin: false, cancellationToken)).ToActionResult(this);

    /// <summary>The leave requests of your squads' students, newest first (phase D).</summary>
    [HttpGet("leave-requests")]
    [ProducesResponseType<IReadOnlyList<LeaveRequestDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> LeaveRequests([FromServices] DecideLeaveHandler handler, CancellationToken cancellationToken) =>
        (await handler.ListAsync(asAdmin: false, cancellationToken)).ToActionResult(this);

    /// <summary>Approve (the student's deadlines move later) or reject a leave request.</summary>
    [HttpPost("leave-requests/{id:guid}/decide")]
    [ProducesResponseType<LeaveRequestDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> DecideLeave(
        Guid id, [FromBody] DecideLeaveRequest request, [FromServices] DecideLeaveHandler handler, CancellationToken cancellationToken) =>
        (await handler.DecideAsync(id, request, asAdmin: false, cancellationToken)).ToActionResult(this);

    [HttpPost("squads/{id:guid}/links/check")]
    [ProducesResponseType<IReadOnlyList<LinkRowDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CheckLinks(Guid id, [FromServices] CheckSquadLinksHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>"Mark as late" with a reason; the admins and the squad's students are told.</summary>
    [HttpPost("squads/{id:guid}/late")]
    [ProducesResponseType<DelayDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MarkLate(Guid id, [FromBody] MarkLateRequest request, [FromServices] MarkSquadLateHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>"Propose date change": a new end date for the running sprint, for the admin to approve.</summary>
    [HttpPost("squads/{id:guid}/date-change")]
    [ProducesResponseType<DateChangeDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ProposeDateChange(
        Guid id, [FromBody] ProposeDateChangeRequest request, [FromServices] ProposeDateChangeHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>"Report to Admin", about one of the mentor's squads or its students, or in general.</summary>
    [HttpPost("reports")]
    [ProducesResponseType<MentorReportDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SendReport([FromBody] SendMentorReportRequest request, [FromServices] SendMentorReportHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>The mentor's reports with the admin's replies, newest first.</summary>
    [HttpGet("reports")]
    [ProducesResponseType<IReadOnlyList<MentorReportDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Reports([FromServices] GetMyMentorReportsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>The Reviews page: waiting, drafts, student reviews, history and the review turnaround (M4).</summary>
    [HttpGet("reviews")]
    [ProducesResponseType<ReviewsPageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Reviews([FromServices] GetMentorReviewsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>The review screen of the waiting round, or of a past round (read only).</summary>
    [HttpGet("squads/{id:guid}/review-sheet")]
    [ProducesResponseType<ReviewSheetDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ReviewSheet(Guid id, [FromQuery] int? round, [FromServices] GetReviewSheetHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, round, cancellationToken)).ToActionResult(this);

    /// <summary>Saves one student's scores and texts; with done, they must all be filled.</summary>
    [HttpPut("squads/{id:guid}/review-sheet/students/{studentId:guid}")]
    [ProducesResponseType<StudentReviewDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveStudentReview(
        Guid id, Guid studentId, [FromBody] SaveStudentReviewRequest request, [FromServices] SaveStudentReviewHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, studentId, request, cancellationToken)).ToActionResult(this);

    /// <summary>"Save draft" of the squad decision and feedback.</summary>
    [HttpPut("squads/{id:guid}/review-sheet/draft")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SaveDraft(
        Guid id, [FromBody] SaveReviewDraftRequest request, [FromServices] SaveReviewDraftHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToNoContent(this);

    /// <summary>Submits the round: Approve completes the squad, Request changes sends it back with the feedback.</summary>
    [HttpPost("squads/{id:guid}/review-sheet/submit")]
    [ProducesResponseType<ProjectStatusDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Submit(
        Guid id, [FromBody] ReviewProjectRequest request, [FromServices] SubmitReviewSheetHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>The squad's group chat, the last 50 messages; with before, the 50 before that time.</summary>
    [HttpGet("squads/{id:guid}/chat")]
    [ProducesResponseType<ChatMessagesResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Chat(Guid id, [FromQuery] DateTime? before, [FromServices] GetMonitorSquadChatHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, before, cancellationToken)).ToActionResult(this);

    [HttpPost("squads/{id:guid}/chat")]
    [ProducesResponseType<ChatMessageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SendChat(
        Guid id, [FromBody] SquadChatSendRequest request, [FromServices] SendMonitorSquadChatHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    [HttpPost("squads/{id:guid}/chat/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ReadChat(Guid id, [FromServices] MarkMonitorSquadChatReadHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToNoContent(this);

    // ---------- Phase 2: students, calendar, announcements, reports, settings (M5–M9) ----------

    /// <summary>My students: the students of the mentor's current squads, and their mentees (M5).</summary>
    [HttpGet("my-students")]
    [ProducesResponseType<MyStudentsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MyStudents([FromServices] GetMyStudentsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>One student's page; 403 NOT_YOUR_STUDENT for a student in none of the mentor's squads or mentees.</summary>
    [HttpGet("my-students/{id:guid}")]
    [ProducesResponseType<StudentPageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MyStudent(Guid id, [FromServices] GetMyStudentHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>A note on the student ("Write review" outside a sprint review); shared ones reach the student.</summary>
    [HttpPost("my-students/{id:guid}/notes")]
    [ProducesResponseType<StudentNoteDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AddNote(Guid id, [FromBody] AddStudentNoteRequest request, [FromServices] AddStudentNoteHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>Sprint starts and ends, review due dates, sessions and time off between two times (M6).</summary>
    [HttpGet("calendar")]
    [ProducesResponseType<CalendarDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Calendar([FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromServices] GetMentorCalendarHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(from?.ToUniversalTime(), to?.ToUniversalTime(), cancellationToken)).ToActionResult(this);

    /// <summary>"Move session" to another of the mentor's weekly times.</summary>
    [HttpPost("sessions/{id:guid}/move")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MoveSession(Guid id, [FromBody] MoveSessionRequest request, [FromServices] MoveMentorSessionHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToNoContent(this);

    [HttpPost("sessions/{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> CancelSession(Guid id, [FromServices] CancelMentorSessionHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToNoContent(this);

    [HttpPost("time-off")]
    [ProducesResponseType<TimeOffDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AddTimeOff([FromBody] AddTimeOffRequest request, [FromServices] AddTimeOffHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    [HttpPost("time-off/{id:guid}/remove")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveTimeOff(Guid id, [FromServices] RemoveTimeOffHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToNoContent(this);

    /// <summary>The audience to choose from, and the mentor's drafts, scheduled and sent announcements with their read share (M7).</summary>
    [HttpGet("announcements")]
    [ProducesResponseType<MentorAnnouncementsPageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Announcements([FromServices] GetMentorAnnouncementsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Saves an announcement: mode Draft, Schedule (with sendAtUtc) or Now.</summary>
    [HttpPost("announcements")]
    [ProducesResponseType<MentorAnnouncementDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveAnnouncement(
        [FromBody] SaveMentorAnnouncementRequest request, [FromServices] SaveMentorAnnouncementHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>The squad report (M8); from and to (yyyy-MM-dd) limit the sprints.</summary>
    [HttpGet("reports/squads/{id:guid}")]
    [ProducesResponseType<SquadReportDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SquadReport(
        Guid id, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromServices] GetSquadReportHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, from, to, cancellationToken)).ToActionResult(this);

    [HttpGet("reports/students/{id:guid}")]
    [ProducesResponseType<StudentReportDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> StudentReport(Guid id, [FromServices] GetStudentReportHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Weekly trends of one of the monitor's squads (or all of them) from..to (yyyy-MM-dd, the last 12 weeks by default).</summary>
    [HttpGet("reports/trends")]
    [ProducesResponseType<JuniorHub.Application.Reports.TrendsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ReportTrends(
        [FromQuery] Guid? squadId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromServices] JuniorHub.Application.Reports.GetMonitorTrendsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(squadId, from, to, cancellationToken)).ToActionResult(this);

    /// <summary>The squad report as an Excel file: Summary, Trends, Members and Sprints (lang=en|ar).</summary>
    [HttpGet("reports/export")]
    [Produces(JuniorHub.Application.Common.Xlsx.XlsxWriter.ContentType, "application/problem+json")]
    public async Task<IActionResult> ExportReport(
        [FromQuery] Guid? squadId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? lang,
        [FromServices] JuniorHub.Application.Reports.ExportMonitorReportHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(squadId, from, to, lang, cancellationToken)).ToFileResult(this);

    /// <summary>Counts a PDF export ("Reports exported").</summary>
    [HttpPost("reports/exports")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RecordExport([FromBody] RecordExportRequest request, [FromServices] RecordReportExportHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToNoContent(this);

    /// <summary>Profile and settings: stats, capacity, email notifications, password date and track requests (M9).</summary>
    [HttpGet("settings")]
    [ProducesResponseType<MentorSettingsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Settings([FromServices] GetMentorSettingsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    [HttpPut("settings/notifications")]
    [ProducesResponseType<NotificationSettingsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveNotifications(
        [FromBody] NotificationSettingsDto request, [FromServices] SaveNotificationSettingsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>Changes the mentor's password with the current one (same rules as the students').</summary>
    [EnableRateLimiting(RateLimits.Auth)]
    [HttpPut("me/password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest request, [FromServices] ChangePasswordHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request, RefreshCookie.Read(Request) is not null, cancellationToken);
        if (!result.IsSuccess) return result.Error!.ToProblem(HttpContext);
        if (result.Value!.RefreshToken is { } refreshToken) RefreshCookie.Write(Response, refreshToken);
        return NoContent();
    }
}

/// <summary>The admin's side of the mentor area: sprint date changes the monitors propose, and the mentors' reports.</summary>
[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "Admin")]
[AllowWithoutTrack]
public sealed class AdminMentorAreaController : ControllerBase
{
    /// <summary>Date changes; pending ones unless status is given (Pending, Approved, Rejected).</summary>
    [HttpGet("date-change-requests")]
    [ProducesResponseType<IReadOnlyList<DateChangeRowDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> DateChanges([FromQuery] RequestStatus? status, [FromServices] GetDateChangeRequestsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(status ?? RequestStatus.Pending, cancellationToken)).ToActionResult(this);

    /// <summary>Moves the sprint's end date to the proposed one.</summary>
    [HttpPost("date-change-requests/{id:guid}/approve")]
    [ProducesResponseType<DateChangeRowDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ApproveDateChange(Guid id, [FromServices] DecideDateChangeHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, true, new DecideDateChangeRequest(null), cancellationToken)).ToActionResult(this);

    [HttpPost("date-change-requests/{id:guid}/reject")]
    [ProducesResponseType<DateChangeRowDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> RejectDateChange(
        Guid id, [FromBody] DecideDateChangeRequest? request, [FromServices] DecideDateChangeHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, false, request ?? new DecideDateChangeRequest(null), cancellationToken)).ToActionResult(this);

    /// <summary>The mentors' reports, newest first; answered=false for the open ones.</summary>
    [HttpGet("mentor-reports")]
    [ProducesResponseType<IReadOnlyList<MentorReportDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MentorReports([FromQuery] bool? answered, [FromServices] GetMentorReportsForAdminHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(answered, cancellationToken)).ToActionResult(this);

    /// <summary>How many students and squads a mentor may take ("Capacity, set by the Admin").</summary>
    [HttpPut("mentors/{id:guid}/capacity")]
    [ProducesResponseType<MentorCapacityDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SetCapacity(Guid id, [FromBody] SetCapacityRequest request, [FromServices] SetMentorCapacityHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    [HttpPost("mentor-reports/{id:guid}/reply")]
    [ProducesResponseType<MentorReportDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Reply(
        Guid id, [FromBody] ReplyMentorReportRequest request, [FromServices] ReplyMentorReportHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);
}
