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

    /// <summary>
    /// Every student of the teacher's classes (or one class with classId) with lessons, problems, mastery, time and status,
    /// and the counts for the filters (review notes of 25 Oct 2026).
    /// </summary>
    [HttpGet("students")]
    [ProducesResponseType<TeacherStudentsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Students(
        [FromQuery] Guid? classId, [FromServices] GetTeacherStudentsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(classId, cancellationToken)).ToActionResult(this);

    [HttpGet("classes")]
    [ProducesResponseType<IReadOnlyList<TeacherClassDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Classes([FromServices] GetTeacherClassesHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    /// <summary>Adds a class in one of the teacher's grades; students join it with its code. 409 CLASS_EXISTS.</summary>
    [HttpPost("classes")]
    [ProducesResponseType<TeacherClassDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AddClass([FromBody] AddClassRequest request, [FromServices] AddClassHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(request, ct)).ToActionResult(this);

    /// <summary>Adds a student account to the class by its email, at once. 404 STUDENT_ACCOUNT_NOT_FOUND, 409 ALREADY_IN_CLASS.</summary>
    [HttpPost("classes/{id:guid}/students")]
    [ProducesResponseType<TeacherClassDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AddStudent(Guid id, [FromBody] AddClassStudentRequest request, [FromServices] AddClassStudentHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, request, ct)).ToActionResult(this);

    /// <summary>Emails the class's invite link (the website's /join/{code}). 503 INVITE_NOT_SENT when the email fails.</summary>
    [HttpPost("classes/{id:guid}/invite")]
    [ProducesResponseType<ClassInviteSentDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Invite(Guid id, [FromBody] SendClassInviteRequest request, [FromServices] SendClassInviteHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, request, ct)).ToActionResult(this);

    /// <summary>Removes an empty class (no students, assignments, lessons or requests). 409 CLASS_NOT_EMPTY.</summary>
    [HttpDelete("classes/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveClass(Guid id, [FromServices] RemoveClassHandler handler, CancellationToken ct) =>
        NoContentOr(await handler.HandleAsync(id, ct));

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

    // ---------- Curriculum (T4-T5) ----------

    /// <summary>Curriculum tree (Unit -> Lesson -> Problem) optionally filtered by subject and grade.</summary>
    [HttpGet("curriculum")]
    [ProducesResponseType<IReadOnlyList<JuniorHub.Application.Teachers.CurriculumUnitDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCurriculum(
        [FromQuery] string? subject,
        [FromQuery] int? grade,
        [FromServices] JuniorHub.Application.Teachers.GetCurriculumHandler handler,
        CancellationToken ct) =>
        (await handler.HandleAsync(subject, grade, ct)).ToActionResult(this);

    /// <summary>Create a new curriculum unit.</summary>
    [HttpPost("curriculum/units")]
    [ProducesResponseType<JuniorHub.Application.Teachers.CurriculumUnitDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateUnit(
        [FromBody] JuniorHub.Application.Teachers.CreateCurriculumUnitRequest request,
        [FromServices] JuniorHub.Application.Teachers.CreateCurriculumUnitHandler handler,
        CancellationToken ct) =>
        (await handler.HandleAsync(request, ct)).ToActionResult(this);

    /// <summary>Update an existing curriculum unit.</summary>
    [HttpPut("curriculum/units/{id:guid}")]
    [ProducesResponseType<JuniorHub.Application.Teachers.CurriculumUnitDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateUnit(
        Guid id,
        [FromBody] JuniorHub.Application.Teachers.UpdateCurriculumUnitRequest request,
        [FromServices] JuniorHub.Application.Teachers.UpdateCurriculumUnitHandler handler,
        CancellationToken ct) =>
        (await handler.HandleAsync(id, request, ct)).ToActionResult(this);

    /// <summary>Create a lesson under a curriculum unit.</summary>
    [HttpPost("curriculum/lessons")]
    [ProducesResponseType<JuniorHub.Application.Teachers.CurriculumLessonDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateLesson(
        [FromBody] JuniorHub.Application.Teachers.CreateCurriculumLessonRequest request,
        [FromServices] JuniorHub.Application.Teachers.CreateCurriculumLessonHandler handler,
        CancellationToken ct) =>
        (await handler.HandleAsync(request, ct)).ToActionResult(this);

    /// <summary>Update an existing lesson.</summary>
    [HttpPut("curriculum/lessons/{id:guid}")]
    [ProducesResponseType<JuniorHub.Application.Teachers.CurriculumLessonDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateLesson(
        Guid id,
        [FromBody] JuniorHub.Application.Teachers.UpdateCurriculumLessonRequest request,
        [FromServices] JuniorHub.Application.Teachers.UpdateCurriculumLessonHandler handler,
        CancellationToken ct) =>
        (await handler.HandleAsync(id, request, ct)).ToActionResult(this);

    /// <summary>Create a problem under a lesson.</summary>
    [HttpPost("curriculum/problems")]
    [ProducesResponseType<JuniorHub.Application.Teachers.CurriculumProblemDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateProblem(
        [FromBody] JuniorHub.Application.Teachers.CreateCurriculumProblemRequest request,
        [FromServices] JuniorHub.Application.Teachers.CreateCurriculumProblemHandler handler,
        CancellationToken ct) =>
        (await handler.HandleAsync(request, ct)).ToActionResult(this);

    /// <summary>Update problem details.</summary>
    [HttpPut("curriculum/problems/{id:guid}")]
    [ProducesResponseType<JuniorHub.Application.Teachers.CurriculumProblemDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateProblem(
        Guid id,
        [FromBody] JuniorHub.Application.Teachers.UpdateCurriculumProblemRequest request,
        [FromServices] JuniorHub.Application.Teachers.UpdateCurriculumProblemHandler handler,
        CancellationToken ct) =>
        (await handler.HandleAsync(id, request, ct)).ToActionResult(this);

    // ---------- Gradebook (T7) ----------

    /// <summary>Class gradebook heatmap with student x assignment/lesson scores and averages.</summary>
    [HttpGet("classes/{id:guid}/gradebook")]
    [ProducesResponseType<JuniorHub.Application.Teachers.GradebookDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetGradebook(
        Guid id,
        [FromQuery] Guid? unitId,
        [FromQuery] string? tab,
        [FromServices] JuniorHub.Application.Teachers.GetClassGradebookHandler handler,
        CancellationToken ct) =>
        (await handler.HandleAsync(id, unitId, tab, ct)).ToActionResult(this);

    /// <summary>Export class gradebook heatmap as CSV download.</summary>
    [HttpGet("classes/{id:guid}/gradebook/export")]
    public async Task<IActionResult> ExportGradebook(
        Guid id,
        [FromQuery] Guid? unitId,
        [FromQuery] string? tab,
        [FromServices] JuniorHub.Application.Teachers.ExportClassGradebookCsvHandler handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, unitId, tab, ct);
        return File(result.Value!, "text/csv", $"gradebook-class-{id}.csv");
    }

    private IActionResult NoContentOr(JuniorHub.Application.Common.Result<bool> result) =>
        result.IsSuccess ? NoContent() : result.Error!.ToProblem(HttpContext);
}
