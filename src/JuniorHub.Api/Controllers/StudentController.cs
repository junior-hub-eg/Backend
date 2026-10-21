using JuniorHub.Api.Http;
using JuniorHub.Application.Hub;
using JuniorHub.Application.Learning;
using JuniorHub.Application.Students;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace JuniorHub.Api.Controllers;

/// <summary>Endpoints about the signed-in student. They need the Student role (the fallback policy).</summary>
[ApiController]
[Route("api/v1")]
public sealed class StudentController : ControllerBase
{
    /// <summary>The current student's profile.</summary>
    [AllowWithoutTrack]
    [HttpGet("me")]
    [ProducesResponseType<MeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Me([FromServices] GetMeHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Choose a cartoon avatar: "{character}-{emotion}", e.g. "girl-1-strong" (boy-1..4, girl-1..4; smile, happy, laughs, good, ok, in-love, reading, thinking, listening, texting, strong, surprised, neutral, sad, scared, crying).</summary>
    [AllowWithoutTrack]
    [HttpPut("me/avatar")]
    [ProducesResponseType<MeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ChangeAvatar(
        [FromBody] ChangeAvatarRequest request, [FromServices] ChangeAvatarHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>Boy or girl, once, for a student who was not asked at sign-up or activation ("Male" or "Female").</summary>
    [AllowWithoutTrack]
    [HttpPut("me/gender")]
    [ProducesResponseType<MeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SetGender(
        [FromBody] SetGenderRequest request, [FromServices] SetGenderHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>
    /// Change the password with the current one (Settings). Other devices are signed out; this one stays signed in.
    /// 400 CURRENT_PASSWORD_WRONG or SAME_PASSWORD.
    /// </summary>
    [AllowWithoutTrack]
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

    /// <summary>The services hub: XP, streak, the four services and "This week at school" (US-04, US-06).</summary>
    [AllowWithoutTrack]
    [HttpGet("hub")]
    [ProducesResponseType<HubResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Hub([FromServices] GetHubHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Start learning a track and put it in focus (several tracks at once). Choosing the track in focus again changes nothing.</summary>
    [AllowWithoutTrack]
    [HttpPut("student/track")]
    [ProducesResponseType<SelectTrackResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SelectTrack(
        [FromBody] SelectTrackRequest request, [FromServices] SelectTrackHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>Modules and lessons of the track in focus, with each lesson's status ("Lessons coming soon" when it has none).</summary>
    [HttpGet("student/track/lessons")]
    [ProducesResponseType<TrackLessonsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> TrackLessons([FromServices] GetTrackLessonsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Total XP, streak and badges with earned dates.</summary>
    [HttpGet("student/achievements")]
    [ProducesResponseType<AchievementsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Achievements([FromServices] GetAchievementsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);
}
