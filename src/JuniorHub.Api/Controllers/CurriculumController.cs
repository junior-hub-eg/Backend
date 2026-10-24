using JuniorHub.Api.Http;
using JuniorHub.Application.Teachers;
using JuniorHub.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// AI Curriculum for students (4. الطالب): curriculum tree, practice problems from database,
/// attempts tracking, and the "My Class" tab with the teacher's published units and assignments.
/// </summary>
[ApiController]
[AllowWithoutTrack]
public sealed class CurriculumController : ControllerBase
{
    private Guid? TryGetStudentId() =>
        Guid.TryParse(User.FindFirst(JwtClaims.Subject)?.Value, out var id) ? id : null;

    /// <summary>
    /// Returns the curriculum tree (Units -> Lessons -> Problems) for a subject and grade.
    /// If signed in as a student, includes completion stats and best scores.
    /// Maps to /learner/ai-curriculum.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("api/v1/curriculum")]
    [HttpGet("api/v1/learner/ai-curriculum")]
    [ProducesResponseType<StudentCurriculumTreeDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCurriculumTree(
        [FromQuery] string? subject = "mathematics",
        [FromQuery] int? grade = null,
        [FromServices] GetStudentCurriculumTreeHandler handler = null!,
        CancellationToken cancellationToken = default)
    {
        var tree = await handler.HandleAsync(TryGetStudentId(), subject, grade, cancellationToken);
        return Ok(tree);
    }

    /// <summary>
    /// Gets a single practice problem by ID, including statement, hints, simulation params, and previous attempts.
    /// Maps to /learner/ai-curriculum/mathematics/[problemId].
    /// </summary>
    [AllowAnonymous]
    [HttpGet("api/v1/curriculum/problems/{id:guid}")]
    [HttpGet("api/v1/learner/ai-curriculum/{subject}/{id:guid}")]
    [ProducesResponseType<CurriculumProblemDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProblemDetail(
        Guid id,
        string? subject = null,
        [FromServices] GetCurriculumProblemDetailHandler handler = null!,
        CancellationToken cancellationToken = default)
    {
        var result = await handler.HandleAsync(id, TryGetStudentId(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Submits a student's attempt on a curriculum problem (steps, error step, score, time taken).
    /// </summary>
    [HttpPost("api/v1/curriculum/problems/{id:guid}/attempt")]
    [HttpPost("api/v1/learner/ai-curriculum/problems/{id:guid}/attempt")]
    [ProducesResponseType<ProblemAttemptDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SubmitAttempt(
        Guid id,
        [FromBody] SubmitProblemAttemptRequest request,
        [FromServices] SubmitProblemAttemptHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>
    /// "My Class" tab for the signed-in student: teacher's published curriculum units and active assignments.
    /// </summary>
    [HttpGet("api/v1/student/curriculum/my-class")]
    [HttpGet("api/v1/student/my-class-curriculum")]
    [ProducesResponseType<StudentClassCurriculumDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyClassCurriculum(
        [FromServices] GetStudentClassCurriculumHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);
}
