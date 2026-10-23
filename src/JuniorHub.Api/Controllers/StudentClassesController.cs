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
}
