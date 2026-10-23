using JuniorHub.Api.Http;
using JuniorHub.Application.Teachers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// School teachers (23 Oct 2026): their classes (their school's classes in their grades), join codes and requests, the
/// weekly plan, assignments and grading, students' questions, and the dashboard.
/// </summary>
[ApiController]
[Route("api/v1/teacher")]
[Authorize(Roles = TeacherRole)]
[AllowWithoutTrack]
public sealed class TeacherController : ControllerBase
{
    private const string TeacherRole = "Teacher";

    /// <summary>The signed-in teacher: school, subjects and grades.</summary>
    [HttpGet("me")]
    [ProducesResponseType<TeacherProfileDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Me([FromServices] GetTeacherHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    /// <summary>The dashboard; classId narrows it to one class.</summary>
    [HttpGet("dashboard")]
    [ProducesResponseType<TeacherDashboardDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Dashboard([FromQuery] Guid? classId, [FromServices] GetTeacherDashboardHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(classId, ct)).ToActionResult(this);

    // ---------- Classes ----------

    [HttpGet("classes")]
    [ProducesResponseType<IReadOnlyList<TeacherClassDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Classes([FromServices] GetTeacherClassesHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    /// <summary>One class: students, join requests, the weekly plan and assignments.</summary>
    [HttpGet("classes/{id:guid}")]
    [ProducesResponseType<TeacherClassDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Class(Guid id, [FromServices] GetTeacherClassHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, ct)).ToActionResult(this);

    /// <summary>Turns auto-accept of join requests on or off.</summary>
    [HttpPatch("classes/{id:guid}")]
    [ProducesResponseType<TeacherClassDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateClass(Guid id, [FromBody] UpdateClassRequest request, [FromServices] UpdateClassHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, request, ct)).ToActionResult(this);

    /// <summary>A new join code; the old one stops working.</summary>
    [HttpPost("classes/{id:guid}/code")]
    [ProducesResponseType<TeacherClassDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> RenewCode(Guid id, [FromServices] RenewClassCodeHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, ct)).ToActionResult(this);

    [HttpPost("classes/{id:guid}/requests/{studentId:guid}/accept")]
    [ProducesResponseType<TeacherClassDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Accept(Guid id, Guid studentId, [FromServices] DecideJoinRequestHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, studentId, accept: true, ct)).ToActionResult(this);

    [HttpPost("classes/{id:guid}/requests/{studentId:guid}/decline")]
    [ProducesResponseType<TeacherClassDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Decline(Guid id, Guid studentId, [FromServices] DecideJoinRequestHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, studentId, accept: false, ct)).ToActionResult(this);

    /// <summary>Takes a student out of the class.</summary>
    [HttpDelete("classes/{id:guid}/students/{studentId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveStudent(Guid id, Guid studentId, [FromServices] RemoveClassStudentHandler handler, CancellationToken ct) =>
        NoContentOr(await handler.HandleAsync(id, studentId, ct));

    // ---------- Plan ----------

    [HttpPost("classes/{id:guid}/plan")]
    [ProducesResponseType<PlanItemDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AddPlanItem(Guid id, [FromBody] AddPlanItemRequest request, [FromServices] AddPlanItemHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, request, ct)).ToActionResult(this);

    [HttpDelete("plan/{itemId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeletePlanItem(Guid itemId, [FromServices] DeletePlanItemHandler handler, CancellationToken ct) =>
        NoContentOr(await handler.HandleAsync(itemId, ct));

    // ---------- Assignments ----------

    [HttpGet("assignments")]
    [ProducesResponseType<IReadOnlyList<AssignmentDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Assignments([FromQuery] Guid? classId, [FromServices] GetTeacherAssignmentsHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(classId, ct)).ToActionResult(this);

    [HttpPost("assignments")]
    [ProducesResponseType<AssignmentDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateAssignment([FromBody] CreateAssignmentRequest request, [FromServices] CreateAssignmentHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(request, ct)).ToActionResult(this);

    /// <summary>One assignment with every student's status, answer and grade.</summary>
    [HttpGet("assignments/{id:guid}")]
    [ProducesResponseType<AssignmentDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Assignment(Guid id, [FromServices] GetTeacherAssignmentHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, ct)).ToActionResult(this);

    /// <summary>Moves the due date.</summary>
    [HttpPatch("assignments/{id:guid}")]
    [ProducesResponseType<AssignmentDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateAssignment(Guid id, [FromBody] UpdateAssignmentRequest request, [FromServices] UpdateAssignmentHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, request, ct)).ToActionResult(this);

    [HttpPost("assignments/{id:guid}/students/{studentId:guid}/grade")]
    [ProducesResponseType<AssignmentDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Grade(Guid id, Guid studentId, [FromBody] GradeRequest request, [FromServices] GradeSubmissionHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, studentId, request, ct)).ToActionResult(this);

    // ---------- Questions ----------

    /// <summary>Students' questions in the teacher's classes; open ones only unless all=true.</summary>
    [HttpGet("questions")]
    [ProducesResponseType<IReadOnlyList<ClassQuestionDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Questions([FromQuery] bool all, [FromServices] GetTeacherQuestionsHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(openOnly: !all, ct)).ToActionResult(this);

    [HttpPost("questions/{id:guid}/answer")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Answer(Guid id, [FromBody] AnswerQuestionRequest request, [FromServices] AnswerQuestionHandler handler, CancellationToken ct) =>
        NoContentOr(await handler.HandleAsync(id, request, ct));

    private IActionResult NoContentOr(JuniorHub.Application.Common.Result<bool> result) =>
        result.IsSuccess ? NoContent() : result.Error!.ToProblem(HttpContext);
}
