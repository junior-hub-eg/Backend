using JuniorHub.Api.Http;
using JuniorHub.Application.Reports;
using JuniorHub.Application.Teachers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// The admin watches the teachers (27 Oct 2026): the list, and each teacher's own pages as the teacher sees them (dashboard,
/// classes, students, assignments, questions, messages, calendar and progress). Read only; the admin does not act for them.
/// </summary>
[ApiController]
[Route("api/v1/admin/teachers")]
[Authorize(Roles = "Admin")]
[AllowWithoutTrack]
[ViewAsTeacher]
public sealed class AdminTeachersController : ControllerBase
{
    /// <summary>Every teacher with classes, students, grading and open questions, and the numbers on top.</summary>
    [HttpGet]
    [ProducesResponseType<AdminTeachersPageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Teachers([FromServices] GetAdminTeachersHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    [HttpGet("{teacherId:guid}")]
    [ProducesResponseType<AdminTeacherDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Teacher(Guid teacherId, [FromServices] GetAdminTeacherHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(teacherId, ct)).ToActionResult(this);

    /// <summary>The teacher's dashboard; classId narrows it to one class.</summary>
    [HttpGet("{teacherId:guid}/dashboard")]
    [ProducesResponseType<TeacherDashboardDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Dashboard(Guid teacherId, [FromQuery] Guid? classId, [FromServices] GetTeacherDashboardHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(classId, ct)).ToActionResult(this);

    [HttpGet("{teacherId:guid}/students")]
    [ProducesResponseType<TeacherStudentsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Students(Guid teacherId, [FromQuery] Guid? classId, [FromServices] GetTeacherStudentsHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(classId, ct)).ToActionResult(this);

    [HttpGet("{teacherId:guid}/classes")]
    [ProducesResponseType<IReadOnlyList<TeacherClassDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Classes(Guid teacherId, [FromServices] GetTeacherClassesHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    /// <summary>One class: students, join requests, the weekly plan and assignments.</summary>
    [HttpGet("{teacherId:guid}/classes/{id:guid}")]
    [ProducesResponseType<TeacherClassDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Class(Guid teacherId, Guid id, [FromServices] GetTeacherClassHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, ct)).ToActionResult(this);

    [HttpGet("{teacherId:guid}/assignments")]
    [ProducesResponseType<IReadOnlyList<AssignmentDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Assignments(Guid teacherId, [FromQuery] Guid? classId, [FromServices] GetTeacherAssignmentsHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(classId, ct)).ToActionResult(this);

    /// <summary>One assignment with every student's status, answer and grade.</summary>
    [HttpGet("{teacherId:guid}/assignments/{id:guid}")]
    [ProducesResponseType<AssignmentDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Assignment(Guid teacherId, Guid id, [FromServices] GetTeacherAssignmentHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, ct)).ToActionResult(this);

    /// <summary>Students' questions in the teacher's classes; open ones only unless all=true.</summary>
    [HttpGet("{teacherId:guid}/questions")]
    [ProducesResponseType<IReadOnlyList<ClassQuestionDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Questions(Guid teacherId, [FromQuery] bool all, [FromServices] GetTeacherQuestionsHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(openOnly: !all, ct)).ToActionResult(this);

    /// <summary>Class channels and the conversations with students.</summary>
    [HttpGet("{teacherId:guid}/messages")]
    [ProducesResponseType<TeacherMessagesDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Messages(Guid teacherId, [FromServices] GetTeacherMessagesHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    /// <summary>A conversation with a student; it stays unread for the teacher.</summary>
    [HttpGet("{teacherId:guid}/messages/students/{studentId:guid}")]
    [ProducesResponseType<StudentThreadDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> StudentThread(Guid teacherId, Guid studentId, [FromServices] GetStudentThreadHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(studentId, ct, markRead: false)).ToActionResult(this);

    [HttpGet("{teacherId:guid}/messages/classes/{classId:guid}")]
    [ProducesResponseType<ChannelThreadDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Channel(Guid teacherId, Guid classId, [FromServices] GetChannelHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(classId, ct)).ToActionResult(this);

    /// <summary>Events, due dates and the weekly plan from <c>from</c> (inclusive) to <c>to</c> (exclusive), this week by default.</summary>
    [HttpGet("{teacherId:guid}/calendar")]
    [ProducesResponseType<TeacherCalendarDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Calendar(
        Guid teacherId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromServices] GetTeacherCalendarHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(from, to, ct)).ToActionResult(this);

    /// <summary>The competency matrix of a class (or every class).</summary>
    [HttpGet("{teacherId:guid}/progress")]
    [ProducesResponseType<TeacherProgressDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Progress(
        Guid teacherId, [FromQuery] Guid? classId, [FromQuery] string? basis, [FromServices] GetTeacherProgressHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(classId, basis, ct)).ToActionResult(this);

    [HttpGet("{teacherId:guid}/progress/trends")]
    [ProducesResponseType<TrendsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ProgressTrends(
        Guid teacherId, [FromQuery] Guid? classId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromServices] GetTeacherTrendsHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(classId, from, to, ct)).ToActionResult(this);

    /// <summary>The teacher's class report as an Excel file (lang=en|ar).</summary>
    [HttpGet("{teacherId:guid}/progress/export")]
    [Produces(JuniorHub.Application.Common.Xlsx.XlsxWriter.ContentType, "application/problem+json")]
    public async Task<IActionResult> ExportProgress(
        Guid teacherId, [FromQuery] Guid? classId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? lang,
        [FromServices] ExportTeacherReportHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(classId, from, to, lang, ct)).ToFileResult(this);
}
