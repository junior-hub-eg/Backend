using JuniorHub.Api.Http;
using JuniorHub.Application.Interns;
using JuniorHub.Application.MentorArea;
using JuniorHub.Domain.Enums;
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

    [HttpPost("mentor-reports/{id:guid}/reply")]
    [ProducesResponseType<MentorReportDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Reply(
        Guid id, [FromBody] ReplyMentorReportRequest request, [FromServices] ReplyMentorReportHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);
}
