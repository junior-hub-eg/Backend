using JuniorHub.Api.Http;
using JuniorHub.Application.Mentorship;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>Mentorship: browse mentors, see a profile, and choose or change mentor (US-27 to US-30).</summary>
[ApiController]
[Route("api/v1")]
public sealed class MentorsController : ControllerBase
{
    /// <summary>Active mentors of the track in focus by default; ?track=CODE for another track, ?all=true for every mentor.</summary>
    [HttpGet("mentors")]
    [ProducesResponseType<IReadOnlyList<MentorDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? track, [FromQuery] bool all, [FromServices] GetMentorsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(track, all, cancellationToken)).ToActionResult(this);

    /// <summary>A mentor's profile with the number of students they mentor now.</summary>
    [HttpGet("mentors/{id:guid}")]
    [ProducesResponseType<MentorProfileDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, [FromServices] GetMentorHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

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
}
