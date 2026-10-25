using JuniorHub.Api.Http;
using JuniorHub.Application.Teachers;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// A student's classes and teachers (23 Oct 2026): join a class with its code, the teachers' assignments, and questions
/// to the teachers. Students only (the fallback policy).
/// </summary>
[ApiController]
[Route("api/v1/student")]
[AllowWithoutTrack]
public sealed class StudentClassesController : ControllerBase
{
    [HttpGet("classes")]
    [ProducesResponseType<IReadOnlyList<StudentClassDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Classes([FromServices] GetStudentClassesHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    /// <summary>Joins with the class code: at once when the class auto-accepts, otherwise the teacher accepts.</summary>
    [HttpPost("classes/join")]
    [ProducesResponseType<StudentClassDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Join([FromBody] JoinClassRequest request, [FromServices] JoinClassHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(request, ct)).ToActionResult(this);

    [HttpGet("assignments")]
    [ProducesResponseType<IReadOnlyList<StudentAssignmentDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Assignments([FromServices] GetStudentAssignmentsHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    /// <summary>Submits or changes the answer until the teacher grades it.</summary>
    [HttpPost("assignments/{id:guid}/submit")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Submit(Guid id, [FromBody] SubmitAssignmentRequest request, [FromServices] SubmitAssignmentHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, request, ct);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(HttpContext);
    }

    [HttpGet("questions")]
    [ProducesResponseType<IReadOnlyList<ClassQuestionDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Questions([FromServices] GetStudentQuestionsHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    [HttpPost("questions")]
    [ProducesResponseType<ClassQuestionDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Ask([FromBody] AskQuestionRequest request, [FromServices] AskQuestionHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(request, ct)).ToActionResult(this);

    /// <summary>The class channel: the teacher's messages and broadcasts and the students' replies.</summary>
    [HttpGet("classes/{id:guid}/messages")]
    [ProducesResponseType<ChannelThreadDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ClassMessages(Guid id, [FromServices] GetStudentChannelHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, ct)).ToActionResult(this);

    [HttpPost("classes/{id:guid}/messages")]
    [ProducesResponseType<ThreadMessageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> PostClassMessage(Guid id, [FromBody] PostMessageRequest request, [FromServices] PostStudentChannelMessageHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, request, ct)).ToActionResult(this);

    /// <summary>Lessons, office hours and 1-on-1s the student's teachers scheduled, this week by default.</summary>
    [HttpGet("calendar")]
    [ProducesResponseType<IReadOnlyList<StudentCalendarItemDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Calendar([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromServices] GetStudentCalendarHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(from, to, ct)).ToActionResult(this);
}
