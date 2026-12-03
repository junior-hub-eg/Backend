using JuniorHub.Api.Http;
using JuniorHub.Application.Admin;
using JuniorHub.Application.Interns;
using JuniorHub.Application.MentorArea;
using JuniorHub.Application.Mentorship;
using JuniorHub.Application.Platform;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// Admin features from the review notes of 25 Oct 2026: requests the admin decides on, squad and project management,
/// announcements and the system report. Same rules as <see cref="AdminController"/>: only the Admin account.
/// </summary>
[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "Admin")]
[AllowWithoutTrack]
public sealed class AdminManagementController : ControllerBase
{
    /// <summary>Students who learn a track but have no mentor in it, oldest first.</summary>
    [HttpGet("students/without-mentor")]
    [ProducesResponseType<IReadOnlyList<UnassignedStudentDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> StudentsWithoutMentor([FromServices] GetStudentsWithoutMentorHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>One squad in full: project, seats, members with their progress, sprints and use cases.</summary>
    [HttpGet("squads/{id:guid}/full")]
    [ProducesResponseType<AdminSquadFullDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Squad(Guid id, [FromServices] GetAdminSquadDetailHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>The squad as its monitor sees it: every sprint with its board, the members, links, reviews and delays.</summary>
    [HttpGet("squads/{id:guid}/monitor-detail")]
    [ProducesResponseType<SquadDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MonitorDetail(Guid id, [FromServices] GetAdminSquadMonitorViewHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Edits the squad's name, project title and description (null keeps a field).</summary>
    [HttpPut("squads/{id:guid}/project")]
    [ProducesResponseType<AdminSquadFullDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateProject(
        Guid id, [FromBody] UpdateSquadProjectRequest request, [FromServices] UpdateSquadProjectHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>Adds a use case to the squad's project.</summary>
    [HttpPost("squads/{id:guid}/use-cases")]
    [ProducesResponseType<UseCaseDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AddUseCase(
        Guid id, [FromBody] UseCaseRequest request, [FromServices] AddUseCaseHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    [HttpPut("use-cases/{id:guid}")]
    [ProducesResponseType<UseCaseDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateUseCase(
        Guid id, [FromBody] UseCaseRequest request, [FromServices] UpdateUseCaseHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    [HttpDelete("use-cases/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteUseCase(Guid id, [FromServices] DeleteUseCaseHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToNoContent(this);

    /// <summary>Adds a task to the squad's active sprint, optionally for one member.</summary>
    [HttpPost("squads/{id:guid}/tasks")]
    [ProducesResponseType<AdminSquadFullDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AddTask(
        Guid id, [FromBody] AddSquadTaskRequest request, [FromServices] AddSquadTaskHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>
    /// Adds the active sprint's tasks from an Excel (.xlsx) or CSV sheet (form field "file"): Title, Description,
    /// Assignee (e-mail or name), Story points, Deadline. Without save=true the sheet is only read and shown; nothing is
    /// saved while any row is wrong.
    /// </summary>
    [HttpPost("squads/{id:guid}/tasks/import")]
    [RequestSizeLimit(TaskSheetUpload.MaxBytes)]
    [ProducesResponseType<TaskImportDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> ImportTasks(Guid id, [FromQuery] bool save, [FromServices] ImportSquadTasksHandler handler, CancellationToken cancellationToken) =>
        TaskSheetUpload.ImportAsync(this, id, save, handler, cancellationToken);

    /// <summary>
    /// Closes the squad's active sprint today and starts the next one (Sprint 02, …) for 14 days. Tasks not done yet
    /// move to the new sprint. 409 NO_ACTIVE_SPRINT without an active sprint, SQUAD_COMPLETED for a finished project.
    /// </summary>
    [HttpPost("squads/{id:guid}/sprints/complete")]
    [ProducesResponseType<AdminSquadFullDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CompleteSprint(Guid id, [FromServices] CompleteSquadSprintHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>
    /// "Finish project": the squad is done early, so no new sprint; the project goes straight to review (3 Dec 2026).
    /// 409 PROJECT_NOT_IN_PROGRESS when it is already in review or completed.
    /// </summary>
    [HttpPost("squads/{id:guid}/finish")]
    [ProducesResponseType<AdminSquadFullDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> FinishProject(Guid id, [FromServices] FinishSquadProjectHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Edits or reassigns any task (decision of 2 Dec 2026: the admin controls everything in a squad).</summary>
    [HttpPut("tasks/{id:guid}")]
    [ProducesResponseType<AdminSquadFullDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateTask(
        Guid id, [FromBody] UpdateAdminTaskRequest request, [FromServices] UpdateAdminTaskHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    [HttpDelete("tasks/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteTask(Guid id, [FromServices] DeleteAdminTaskHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToNoContent(this);

    /// <summary>Approves a task in Review, like the monitor (Done, with the TaskDone XP).</summary>
    [HttpPost("tasks/{id:guid}/approve")]
    [ProducesResponseType<MoveTaskResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ApproveTask(Guid id, [FromServices] ApproveTaskHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken, asAdmin: true)).ToActionResult(this);

    [HttpPost("tasks/{id:guid}/return")]
    [ProducesResponseType<MoveTaskResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ReturnTask(
        Guid id, [FromBody] ReturnTaskRequest request, [FromServices] ReturnTaskHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken, asAdmin: true)).ToActionResult(this);

    [HttpPost("tasks/{id:guid}/extend")]
    [ProducesResponseType<MoveTaskResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ExtendTask(
        Guid id, [FromBody] ExtendTaskRequest request, [FromServices] ExtendTaskHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken, asAdmin: true)).ToActionResult(this);

    /// <summary>Renames a sprint or changes its dates.</summary>
    [HttpPut("sprints/{id:guid}")]
    [ProducesResponseType<AdminSquadFullDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateSprint(
        Guid id, [FromBody] UpdateSprintRequest request, [FromServices] UpdateSprintHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>Clear a student's Blocked flag on a task (phase D).</summary>
    [HttpPost("tasks/{id:guid}/unblock")]
    public async Task<IActionResult> UnblockTask(Guid id, [FromServices] UnblockTaskHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, asAdmin: true, cancellationToken)).ToNoContent(this);

    /// <summary>The project clock: a segment per sprint, filled by its tasks done (phase F).</summary>
    [HttpGet("squads/{id:guid}/clock")]
    [ProducesResponseType<ProjectClockDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Clock(Guid id, [FromServices] StaffClockHandler handler, CancellationToken cancellationToken) =>
        (await handler.ClockAsync(id, asAdmin: true, cancellationToken)).ToActionResult(this);

    /// <summary>One sprint of the clock: what each member did, its delays and reviews (phase F).</summary>
    [HttpGet("squads/{id:guid}/sprints/{sprintId:guid}")]
    [ProducesResponseType<SprintReportDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SprintReport(Guid id, Guid sprintId, [FromServices] StaffClockHandler handler, CancellationToken cancellationToken) =>
        (await handler.SprintAsync(id, sprintId, asAdmin: true, cancellationToken)).ToActionResult(this);

    /// <summary>
    /// Approves a submitted project (Completed) or sends it back with changes, as the squad's mentor does (3 Dec 2026).
    /// 409 PROJECT_NOT_IN_REVIEW until every member submitted.
    /// </summary>
    [HttpPost("squads/{id:guid}/review")]
    [ProducesResponseType<ProjectStatusDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ReviewProject(
        Guid id, [FromBody] ReviewProjectRequest request, [FromServices] AdminReviewProjectHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>The squad's demo video and its members' anonymous peer evaluations, averaged (phase E).</summary>
    [HttpGet("squads/{id:guid}/submission")]
    [ProducesResponseType<SubmissionExtrasDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Submission(Guid id, [FromServices] SubmissionExtrasHandler handler, CancellationToken cancellationToken) =>
        (await handler.GetAsync(id, asAdmin: true, cancellationToken)).ToActionResult(this);

    /// <summary>Every squad with its progress, late and blocked tasks, risk, demo, peer evaluations and reviews (phase E).</summary>
    [HttpGet("reports/squads")]
    [ProducesResponseType<IReadOnlyList<SquadReportRowDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SquadsReport([FromServices] SquadsReportHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Every leave request, newest first (phase D).</summary>
    [HttpGet("leave-requests")]
    [ProducesResponseType<IReadOnlyList<LeaveRequestDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> LeaveRequests([FromServices] DecideLeaveHandler handler, CancellationToken cancellationToken) =>
        (await handler.ListAsync(asAdmin: true, cancellationToken)).ToActionResult(this);

    /// <summary>Approve or reject any leave request, like the squad's monitor.</summary>
    [HttpPost("leave-requests/{id:guid}/decide")]
    [ProducesResponseType<LeaveRequestDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> DecideLeave(
        Guid id, [FromBody] DecideLeaveRequest request, [FromServices] DecideLeaveHandler handler, CancellationToken cancellationToken) =>
        (await handler.DecideAsync(id, request, asAdmin: true, cancellationToken)).ToActionResult(this);

    /// <summary>The squad's code and design activity from GitHub and Figma (2 Dec 2026).</summary>
    [HttpGet("squads/{id:guid}/activity")]
    [ProducesResponseType<SquadWorkActivityDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SquadActivity(Guid id, [FromServices] GetWorkActivityHandler handler, CancellationToken cancellationToken) =>
        (await handler.ForSquadAsync(id, asAdmin: true, cancellationToken)).ToActionResult(this);

    /// <summary>The squad's project links for each member, with their GitHub and Figma accounts and access (2 Dec 2026).</summary>
    [HttpGet("squads/{id:guid}/links")]
    [ProducesResponseType<AdminSquadLinksDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ProjectLinks(Guid id, [FromServices] GetProjectLinksHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Replaces the squad's links (each for one member). GitHub links send the member a repository invite.</summary>
    [HttpPut("squads/{id:guid}/links")]
    [ProducesResponseType<AdminSquadLinksDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveProjectLinks(
        Guid id, [FromBody] SaveProjectLinksRequest request, [FromServices] SaveProjectLinksHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>Sends the squad's GitHub invites again.</summary>
    [HttpPost("squads/{id:guid}/links/sync")]
    [ProducesResponseType<AdminSquadLinksDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SyncProjectLinks(Guid id, [FromServices] SyncProjectAccessHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Marks a link (the Figma file) as shared with its member, or not. 409 ACCESS_BY_INVITE for GitHub.</summary>
    [HttpPut("links/{id:guid}/access")]
    [ProducesResponseType<AdminSquadLinksDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MarkLinkAccess(
        Guid id, [FromBody] MarkLinkAccessRequest request, [FromServices] MarkLinkAccessHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>Moves the student to another squad (squadId), or out of their squad (squadId null).</summary>
    [HttpPut("students/{id:guid}/move-squad")]
    [ProducesResponseType<MoveStudentSquadResult>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MoveStudentSquad(
        Guid id, [FromBody] MoveStudentSquadRequest request, [FromServices] MoveStudentSquadHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>The whole system in numbers: users, students, learning, mentorship, squads, teaching, recruitment and platform.</summary>
    [HttpGet("reports/system")]
    [ProducesResponseType<SystemReportDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SystemReport([FromServices] GetSystemReportHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>The newest things students did on the platform (the dashboard's live feed).</summary>
    [HttpGet("activity")]
    [ProducesResponseType<IReadOnlyList<PlatformActivityDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Activity(
        [FromQuery] int? limit, [FromServices] GetPlatformActivityHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(limit, cancellationToken)).ToActionResult(this);

    /// <summary>Squad submissions by track: the mentors review them, the admin follows how each track is doing.</summary>
    [HttpGet("submissions/by-track")]
    [ProducesResponseType<IReadOnlyList<JuniorHub.Application.Interns.TrackSubmissionsDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SubmissionsByTrack(
        [FromServices] JuniorHub.Application.Interns.GetSubmissionsByTrackHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Every announcement, pinned first, newest first.</summary>
    [HttpGet("announcements")]
    [ProducesResponseType<IReadOnlyList<AnnouncementDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Announcements([FromServices] GetAnnouncementsForAdminHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Publishes an announcement for everyone, students (optionally of one track), mentors or teachers.</summary>
    [HttpPost("announcements")]
    [ProducesResponseType<AnnouncementDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AddAnnouncement(
        [FromBody] AnnouncementRequest request, [FromServices] SaveAnnouncementHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(null, request, cancellationToken)).ToActionResult(this);

    [HttpPut("announcements/{id:guid}")]
    [ProducesResponseType<AnnouncementDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateAnnouncement(
        Guid id, [FromBody] AnnouncementRequest request, [FromServices] SaveAnnouncementHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    [HttpDelete("announcements/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteAnnouncement(Guid id, [FromServices] DeleteAnnouncementHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToNoContent(this);

    /// <summary>Mentors' requests to teach another track, waiting for a decision.</summary>
    [HttpGet("mentor-track-requests")]
    [ProducesResponseType<IReadOnlyList<AdminTrackRequestDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> TrackRequests([FromServices] GetPendingTrackRequestsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Accepts: the mentor teaches the track too (listed, matched and booked in it).</summary>
    [HttpPost("mentor-track-requests/{id:guid}/approve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ApproveTrackRequest(Guid id, [FromServices] DecideTrackRequestHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, true, null, cancellationToken)).ToNoContent(this);

    [HttpPost("mentor-track-requests/{id:guid}/reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RejectTrackRequest(
        Guid id, [FromBody] DecideRequestBody? body, [FromServices] DecideTrackRequestHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, false, body?.Reason, cancellationToken)).ToNoContent(this);

    /// <summary>Students' requests to change track, waiting for a decision (26 Oct 2026).</summary>
    [HttpGet("track-change-requests")]
    [ProducesResponseType<IReadOnlyList<JuniorHub.Application.Learning.AdminTrackChangeRequestDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> TrackChangeRequests(
        [FromServices] JuniorHub.Application.Learning.GetTrackChangeRequestsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Accepts the request: the student starts the track and it goes in focus.</summary>
    [HttpPost("track-change-requests/{id:guid}/approve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ApproveTrackChange(
        Guid id, [FromServices] JuniorHub.Application.Learning.ApproveTrackChangeHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToNoContent(this);

    /// <summary>Rejects the request; the student keeps their track.</summary>
    [HttpPost("track-change-requests/{id:guid}/reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RejectTrackChange(
        Guid id, [FromBody] DecideRequestBody? body, [FromServices] JuniorHub.Application.Learning.RejectTrackChangeHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, body ?? new DecideRequestBody(null), cancellationToken)).ToNoContent(this);

    /// <summary>Students' requests to change their mentor, waiting for a decision.</summary>
    [HttpGet("mentor-requests")]
    [ProducesResponseType<IReadOnlyList<AdminMentorRequestDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MentorRequests([FromServices] GetMentorChangeRequestsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Accepts the request: the student gets the requested mentor in that track.</summary>
    [HttpPost("mentor-requests/{id:guid}/approve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ApproveMentorRequest(Guid id, [FromServices] ApproveMentorChangeHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToNoContent(this);

    /// <summary>Rejects the request; the student keeps their mentor.</summary>
    [HttpPost("mentor-requests/{id:guid}/reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RejectMentorRequest(
        Guid id, [FromBody] DecideRequestBody? body, [FromServices] RejectMentorChangeHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, body ?? new DecideRequestBody(null), cancellationToken)).ToNoContent(this);
}
