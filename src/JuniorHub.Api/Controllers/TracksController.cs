using JuniorHub.Domain.Enums;
using JuniorHub.Api.Http;
using JuniorHub.Application.Learning;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>Tracks: intro videos and the track quiz (US-15 to US-17).</summary>
[ApiController]
[Route("api/v1/tracks")]
public sealed class TracksController : ControllerBase
{
    /// <summary>The 8 tracks with video count. Accessible without sign-in.</summary>
    [Microsoft.AspNetCore.Authorization.AllowAnonymous]
    [AllowWithoutTrack]
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TrackSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromServices] GetTracksHandler handler,
        [FromServices] GetPublicTracksHandler publicHandler,
        CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return (await handler.HandleAsync(cancellationToken)).ToActionResult(this);
        }
        var publicTracks = await publicHandler.HandleAsync(cancellationToken);
        return Ok(publicTracks.Select(t => new TrackSummaryDto(
            t.Code, t.Name, t.ShortDescription, t.IconKey, t.HasLessons, t.VideoCount,
            null, false, false)));
    }

    /// <summary>A track's videos with the student's progress, and its quiz (no answers) with whether it is unlocked.</summary>
    [HttpGet("{code}")]
    [ProducesResponseType<TrackDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(string code, [FromServices] GetTrackHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(code, cancellationToken)).ToActionResult(this);

    /// <summary>"I know my track": the track's 6 technical questions (2 per level), without the answers.</summary>
    [AllowWithoutTrack]
    [HttpGet("{code}/placement")]
    [ProducesResponseType<PlacementTestDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Placement(string code, [FromServices] GetPlacementTestHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(code, cancellationToken)).ToActionResult(this);

    /// <summary>Submit the placement test: one option index per question. Finds the level and starts the track at it.</summary>
    [AllowWithoutTrack]
    [HttpPost("{code}/placement")]
    [ProducesResponseType<PlacementResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SubmitPlacement(
        string code, [FromBody] QuizAnswersRequest request, [FromServices] SubmitPlacementTestHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(code, request, cancellationToken)).ToActionResult(this);

    /// <summary>The track's courses (HTML, CSS…) in order, each with its 3 levels, lessons, exam and what is open.</summary>
    [HttpGet("{code}/courses")]
    [ProducesResponseType<TrackCoursesDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Courses(string code, [FromServices] GetTrackCoursesHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(code, cancellationToken)).ToActionResult(this);

    /// <summary>A level's exam without answers. 403 LEVEL_LOCKED, 409 LEVEL_LESSONS_NOT_DONE before its lessons are done.</summary>
    [HttpGet("{code}/courses/{courseId:guid}/levels/{level}/exam")]
    [ProducesResponseType<LevelExamDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> LevelExam(
        string code, Guid courseId, TrackLevel level, [FromServices] GetLevelExamHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(code, courseId, level, cancellationToken)).ToActionResult(this);

    /// <summary>Submit a level's exam: one option index per question. A pass (2 of 3) finishes the level and opens the next.</summary>
    [HttpPost("{code}/courses/{courseId:guid}/levels/{level}/exam")]
    [ProducesResponseType<LevelExamResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SubmitLevelExam(
        string code, Guid courseId, TrackLevel level, [FromBody] QuizAnswersRequest request, [FromServices] SubmitLevelExamHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(code, courseId, level, request, cancellationToken)).ToActionResult(this);

    /// <summary>The track's modules and lessons with the student's status, also before the track is chosen.</summary>
    [HttpGet("{code}/lessons")]
    [ProducesResponseType<TrackLessonsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Lessons(string code, [FromServices] GetTrackLessonsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(code, cancellationToken)).ToActionResult(this);

    /// <summary>Report the % of a video watched. At 90% it is completed and awards XP once.</summary>
    [HttpPut("{code}/videos/{videoId:guid}/progress")]
    [ProducesResponseType<VideoProgressDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> VideoProgress(
        string code, Guid videoId, [FromBody] VideoProgressRequest request, [FromServices] RecordVideoProgressHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(code, videoId, request, cancellationToken)).ToActionResult(this);

    /// <summary>Submit the track quiz: one option index per question. 409 QUIZ_LOCKED before a video is completed.</summary>
    [HttpPost("{code}/quiz-attempts")]
    [ProducesResponseType<TrackQuizResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Quiz(
        string code, [FromBody] QuizAnswersRequest request, [FromServices] SubmitTrackQuizHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(code, request, cancellationToken)).ToActionResult(this);
}
