using JuniorHub.Api.Http;
using JuniorHub.Application.Mentorship;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>Mentorship: browse mentors, see a profile, and choose or change mentor (US-27 to US-30).</summary>
[ApiController]
[Route("api/v1")]
public sealed class MentorsController : ControllerBase
{
    /// <summary>Active mentors of the track in focus by default; ?track=CODE for another track, ?all=true for every mentor. Also accessible without sign-in.</summary>
    [Microsoft.AspNetCore.Authorization.AllowAnonymous]
    [GateSignedInStudents]
    [HttpGet("mentors")]
    [ProducesResponseType<IReadOnlyList<MentorDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? track,
        [FromQuery] bool all,
        [FromServices] GetMentorsHandler handler,
        [FromServices] GetPublicMentorsHandler publicHandler,
        CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return (await handler.HandleAsync(track, all, cancellationToken)).ToActionResult(this);
        }
        return (await publicHandler.HandleAsync(track, null, null, cancellationToken)).ToActionResult(this);
    }

    /// <summary>A mentor's profile with the number of students they mentor now. Accessible without sign-in.</summary>
    [Microsoft.AspNetCore.Authorization.AllowAnonymous]
    [GateSignedInStudents]
    [HttpGet("mentors/{id:guid}")]
    [ProducesResponseType<MentorProfileDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(
        Guid id,
        [FromServices] GetMentorHandler handler,
        [FromServices] IMentorshipRepository mentorship,
        CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);
        }

        var mentor = await mentorship.GetMentorAsync(id, cancellationToken);
        if (mentor is null) return MentorshipErrors.MentorNotFound.ToProblem(HttpContext);
        var studentCount = await mentorship.CountCurrentStudentsAsync(id, cancellationToken);
        return Ok(new MentorProfileDto(MentorDto.From(mentor, isMine: false), studentCount));
    }

    /// <summary>The current mentor and the history of assignments.</summary>
    [HttpGet("student/mentor")]
    [ProducesResponseType<MyMentorDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Mine([FromServices] GetMyMentorHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Choose or change mentor. 409 ALREADY_YOUR_MENTOR for the current mentor.</summary>
    [HttpPut("student/mentor")]
    [ProducesResponseType<MyMentorDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Choose(
        [FromBody] ChooseMentorRequest request, [FromServices] ChooseMentorHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>The mentor's session times for the next two weeks, with what is still free (1:1, group places).</summary>
    [HttpGet("mentors/{id:guid}/slots")]
    [ProducesResponseType<MentorSlotsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Slots(Guid id, [FromServices] GetMentorSlotsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Book a 1:1 or group session with a mentor of one of your tracks, at one of their times.</summary>
    [HttpPost("student/sessions")]
    [ProducesResponseType<MentorSessionDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Book(
        [FromBody] BookSessionRequest request, [FromServices] BookSessionHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>Your booked sessions that have not ended, soonest first.</summary>
    [HttpGet("student/sessions")]
    [ProducesResponseType<IReadOnlyList<MentorSessionDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Sessions([FromServices] GetMySessionsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Cancel one of your sessions before it starts.</summary>
    [HttpDelete("student/sessions/{id:guid}")]
    [ProducesResponseType<MentorSessionDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(Guid id, [FromServices] CancelSessionHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);
}
