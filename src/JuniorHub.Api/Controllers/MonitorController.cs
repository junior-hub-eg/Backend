using JuniorHub.Api.Http;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Interns;
using JuniorHub.Application.Mentorship;
using JuniorHub.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>Mentor accounts monitor their squads and manage their mentorship workspace (24 Oct 2026).</summary>
[ApiController]
[Route("api/v1/monitor")]
[Authorize(Roles = MentorRole)]
[AllowWithoutTrack]
public sealed class MonitorController : ControllerBase
{
    private const string MentorRole = "Mentor";

    /// <summary>The signed-in mentor.</summary>
    [HttpGet("me")]
    [ProducesResponseType<MentorProfileDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Me([FromServices] GetMonitorProfileHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Updates mentor's own profile.</summary>
    [HttpPut("me")]
    [ProducesResponseType<MentorProfileDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateMe(
        [FromBody] UpdateMentorProfileRequest request,
        [FromServices] UpdateMonitorProfileHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>
    /// The submissions of the squads the mentor monitors, newest first, with counts (review notes of 25 Oct 2026: the
    /// Assignments page moves to the mentor). Filter by status: Submitted, InReview or Approved. Review with squads/{id}/review.
    /// </summary>
    [HttpGet("submissions")]
    [ProducesResponseType<MentorSubmissionsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Submissions(
        [FromQuery] string? status, [FromServices] GetMentorSubmissionsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(status, cancellationToken)).ToActionResult(this);

    /// <summary>
    /// Students of the mentor's track who have no mentor yet, oldest first (review notes of 25 Oct 2026). The screen after
    /// sign-up asks for two with limit=2.
    /// </summary>
    [HttpGet("unassigned-students")]
    [ProducesResponseType<IReadOnlyList<UnassignedStudentDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UnassignedStudents(
        [FromQuery] int? limit, [FromServices] GetUnassignedForMentorHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(limit, cancellationToken)).ToActionResult(this);

    /// <summary>The mentor takes on a student of their track who has no mentor.</summary>
    [HttpPost("unassigned-students/{studentId:guid}/claim")]
    [ProducesResponseType<UnassignedStudentDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ClaimStudent(Guid studentId, [FromServices] ClaimStudentHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(studentId, cancellationToken)).ToActionResult(this);

    /// <summary>The mentor's requests to teach another track, newest first.</summary>
    [HttpGet("track-requests")]
    [ProducesResponseType<IReadOnlyList<MentorTrackRequestDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> TrackRequests([FromServices] GetMyTrackRequestsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Asks the admin to teach another track (review notes of 25 Oct 2026).</summary>
    [HttpPost("track-requests")]
    [ProducesResponseType<MentorTrackRequestDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SendTrackRequest(
        [FromBody] SendTrackRequestBody body, [FromServices] SendTrackRequestHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(body, cancellationToken)).ToActionResult(this);

    /// <summary>Mentor dashboard home screen summary.</summary>
    [HttpGet("home")]
    [ProducesResponseType<MonitorHomeDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Home([FromServices] GetMonitorHomeHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>The squads you monitor: waiting for your review first.</summary>
    [HttpGet("squads")]
    [ProducesResponseType<IReadOnlyList<ProjectStatusDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Squads([FromServices] GetMonitoredSquadsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>One of your squads: the project, each member's links, tasks and submission, and your reviews.</summary>
    [HttpGet("squads/{id:guid}")]
    [ProducesResponseType<MonitoredSquadDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Squad(Guid id, [FromServices] GetMonitoredSquadHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>One of your squads' code and design activity from GitHub and Figma (2 Dec 2026).</summary>
    [HttpGet("squads/{id:guid}/activity")]
    [ProducesResponseType<SquadWorkActivityDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SquadActivity(Guid id, [FromServices] GetWorkActivityHandler handler, CancellationToken cancellationToken) =>
        (await handler.ForSquadAsync(id, asAdmin: false, cancellationToken)).ToActionResult(this);

    /// <summary>Approve the submitted project or request changes.</summary>
    [HttpPost("squads/{id:guid}/review")]
    [ProducesResponseType<ProjectStatusDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Review(
        Guid id, [FromBody] ReviewProjectRequest request, [FromServices] ReviewProjectHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>Mentor sessions list, optionally filtered by status (Upcoming, Completed, NoShow, Cancelled).</summary>
    [HttpGet("sessions")]
    [ProducesResponseType<IReadOnlyList<MonitorSessionDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Sessions(
        [FromQuery] string? status,
        [FromServices] GetMonitorSessionsHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(status, cancellationToken)).ToActionResult(this);

    /// <summary>Details of one session.</summary>
    [HttpGet("sessions/{id:guid}")]
    [ProducesResponseType<MonitorSessionDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Session(
        Guid id,
        [FromServices] GetMonitorSessionHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Update session notes, agenda, topic, and links.</summary>
    [HttpPut("sessions/{id:guid}/notes")]
    public async Task<IActionResult> UpdateNotes(
        Guid id,
        [FromBody] UpdateSessionDetailsRequest request,
        [FromServices] UpdateMonitorSessionHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, null, cancellationToken)).ToActionResult(this);

    /// <summary>Saves the details and sets the status: noShow=true marks a no-show, noShow=false undoes it (completed).</summary>
    [HttpPost("sessions/{id:guid}/status")]
    public async Task<IActionResult> UpdateStatus(
        Guid id,
        [FromBody] UpdateSessionDetailsRequest request,
        [FromQuery] bool? noShow,
        [FromServices] UpdateMonitorSessionHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, noShow, cancellationToken)).ToActionResult(this);

    /// <summary>Mentees assigned to the mentor.</summary>
    [HttpGet("students")]
    [ProducesResponseType<IReadOnlyList<MonitorStudentDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Students([FromServices] GetMonitorStudentsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Detail of a mentee assigned to the mentor.</summary>
    [HttpGet("students/{id:guid}")]
    [ProducesResponseType<MonitorStudentDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Student(
        Guid id,
        [FromServices] GetMonitorStudentHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Ratings and feedback received from students.</summary>
    [HttpGet("feedback")]
    [ProducesResponseType<MonitorFeedbackDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Feedback([FromServices] GetMonitorFeedbackHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Direct message conversations with students.</summary>
    [HttpGet("conversations")]
    [ProducesResponseType<IReadOnlyList<ConversationSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Conversations([FromServices] GetMonitorConversationsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Messages between mentor and a student.</summary>
    [HttpGet("conversations/{studentId:guid}/messages")]
    [ProducesResponseType<IReadOnlyList<DirectMessageDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Messages(
        Guid studentId,
        [FromServices] GetMonitorMessagesHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(studentId, cancellationToken)).ToActionResult(this);

    /// <summary>Send a message to a student.</summary>
    [HttpPost("conversations/{studentId:guid}/messages")]
    [ProducesResponseType<DirectMessageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SendMessage(
        Guid studentId,
        [FromBody] SendMessageRequest request,
        [FromServices] SendMonitorMessageHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(studentId, request, cancellationToken)).ToActionResult(this);

    /// <summary>Mark messages from a student as read.</summary>
    [HttpPost("conversations/{studentId:guid}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkRead(
        Guid studentId,
        [FromServices] MarkMonitorMessagesReadHandler handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(studentId, cancellationToken);
        return NoContent();
    }

    /// <summary>Weekly availability slots and booking window.</summary>
    [HttpGet("availability")]
    [ProducesResponseType<MentorAvailabilityDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Availability([FromServices] GetMonitorAvailabilityHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Save weekly availability slots and booking window.</summary>
    [HttpPut("availability")]
    [ProducesResponseType<MentorAvailabilityDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveAvailability(
        [FromBody] UpdateAvailabilityRequest request,
        [FromServices] UpdateMonitorAvailabilityHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);
}
