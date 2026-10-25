using JuniorHub.Api.Http;
using JuniorHub.Application.Admin;
using JuniorHub.Application.Mentorship;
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
