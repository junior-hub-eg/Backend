using JuniorHub.Api.Http;
using JuniorHub.Application.Learning;
using JuniorHub.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>Lessons with Try on Subject: steps, Try it and the lesson quiz (US-21 to US-25).</summary>
[ApiController]
[Route("api/v1/lessons")]
public sealed class LessonsController : ControllerBase
{
    /// <summary>A lesson: steps, video, Try it, the school link for the student's grade, and quiz questions without answers.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<LessonDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, [FromServices] GetLessonHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Mark SchoolLink, Video or TryIt complete. Repeating it changes nothing.</summary>
    [HttpPut("{id:guid}/steps/{step}")]
    [ProducesResponseType<LessonProgressDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CompleteStep(
        Guid id, LessonStep step, [FromServices] CompleteLessonStepHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, step, cancellationToken)).ToActionResult(this);

    /// <summary>Submit the lesson quiz. All correct finishes the lesson (XP once, the link's badge).</summary>
    [HttpPost("{id:guid}/quiz-attempts")]
    [ProducesResponseType<LessonQuizResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Quiz(
        Guid id, [FromBody] QuizAnswersRequest request, [FromServices] SubmitLessonQuizHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);
}
