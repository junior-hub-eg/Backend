using JuniorHub.Api.Http;
using JuniorHub.Application.Admin;
using JuniorHub.Domain.Enums;
using JuniorHub.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// The admin sees and manages the mentors' sessions, availability and feedback (26 Oct 2026). The capacity is set with
/// PUT admin/mentors/{id}/capacity (AdminMentorAreaController).
/// </summary>
[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "Admin")]
[AllowWithoutTrack]
public sealed class AdminMentorSessionsController : ControllerBase
{
    /// <summary>Sessions across mentors, upcoming first; status is Upcoming, Completed, NoShow or Cancelled.</summary>
    [HttpGet("sessions")]
    [ProducesResponseType<AdminSessionsPageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Sessions(
        [FromQuery] Guid? mentorId, [FromQuery] MentorSessionStatus? status, [FromQuery] DateTime? fromUtc, [FromQuery] DateTime? toUtc,
        [FromQuery] int? page, [FromQuery] int? pageSize, [FromServices] GetAdminSessionsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(mentorId, status, fromUtc?.ToUniversalTime(), toUtc?.ToUniversalTime(), page, pageSize, cancellationToken)).ToActionResult(this);

    /// <summary>What the Mentor Details page needs beyond admin/mentors/{id}: contact, capacity, availability, ratings and session counts.</summary>
    [HttpGet("mentors/{id:guid}/profile")]
    [ProducesResponseType<AdminMentorProfileDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Profile(Guid id, [FromServices] GetAdminMentorProfileHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>The students' session reviews of the mentor, newest first.</summary>
    [HttpGet("mentors/{id:guid}/feedback")]
    [ProducesResponseType<AdminMentorFeedbackPageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Feedback(
        Guid id, [FromQuery] int? page, [FromQuery] int? pageSize, [FromServices] GetAdminMentorFeedbackHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, page, pageSize, cancellationToken)).ToActionResult(this);

    /// <summary>Cancels a booked session; the student and the mentor get a notification with the reason.</summary>
    [HttpPost("mentors/{id:guid}/sessions/{sessionId:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Cancel(
        Guid id, Guid sessionId, [FromBody] CancelSessionByAdminRequest? request, [FromServices] CancelSessionByAdminHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, sessionId, request, cancellationToken)).ToNoContent(this);
}
