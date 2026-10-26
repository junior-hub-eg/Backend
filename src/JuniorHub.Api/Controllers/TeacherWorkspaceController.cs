using System.Text;
using JuniorHub.Api.Http;
using JuniorHub.Application.Students;
using JuniorHub.Application.Teachers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// The teacher pages of the teacher design (26 Oct 2026): Messages (class channels, direct messages, broadcasts),
/// Calendar, Progress (the competency matrix), reminders and certificates to students, and Settings.
/// </summary>
[ApiController]
[Route("api/v1/teacher")]
[Authorize(Roles = "Teacher")]
[AllowWithoutTrack]
public sealed class TeacherWorkspaceController : ControllerBase
{
    // ---------- Messages ----------

    /// <summary>Class channels, the students to message (with the conversation's last message and unread count) and the numbers on top.</summary>
    [HttpGet("messages")]
    [ProducesResponseType<TeacherMessagesDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Messages([FromServices] GetTeacherMessagesHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    /// <summary>The conversation with a student (marked read) and the student's panel: competencies and deliverables.</summary>
    [HttpGet("messages/students/{studentId:guid}")]
    [ProducesResponseType<StudentThreadDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> StudentThread(Guid studentId, [FromServices] GetStudentThreadHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(studentId, ct)).ToActionResult(this);

    [HttpPost("messages/students/{studentId:guid}")]
    [ProducesResponseType<ThreadMessageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SendToStudent(Guid studentId, [FromBody] PostMessageRequest request, [FromServices] SendTeacherMessageHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(studentId, request, ct)).ToActionResult(this);

    [HttpGet("messages/classes/{classId:guid}")]
    [ProducesResponseType<ChannelThreadDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Channel(Guid classId, [FromServices] GetChannelHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(classId, ct)).ToActionResult(this);

    [HttpPost("messages/classes/{classId:guid}")]
    [ProducesResponseType<ThreadMessageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> PostToChannel(Guid classId, [FromBody] PostMessageRequest request, [FromServices] PostChannelMessageHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(classId, request, ct)).ToActionResult(this);

    /// <summary>"New Broadcast Message": to one class or every class; each student is notified.</summary>
    [HttpPost("broadcast")]
    [ProducesResponseType<BroadcastResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Broadcast([FromBody] BroadcastRequest request, [FromServices] BroadcastHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(request, ct)).ToActionResult(this);

    // ---------- Calendar ----------

    /// <summary>Events, assignment due dates and the weekly plan from <c>from</c> (inclusive) to <c>to</c> (exclusive), this week by default; up to 62 days.</summary>
    [HttpGet("calendar")]
    [ProducesResponseType<TeacherCalendarDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Calendar([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromServices] GetTeacherCalendarHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(from, to, ct)).ToActionResult(this);

    /// <summary>The calendar as an .ics file (last week to two months ahead by default), for Google or Outlook.</summary>
    [HttpGet("calendar.ics")]
    public async Task<IActionResult> CalendarFile([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromServices] ExportTeacherCalendarHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(from, to, ct);
        return result.IsSuccess ? File(Encoding.UTF8.GetBytes(result.Value!), "text/calendar", "junior-hub-teacher.ics") : result.Error!.ToProblem(HttpContext);
    }

    /// <summary>Kind: Lesson, OfficeHour, OneOnOne (needs studentId), Review or Meeting. The class or the student is notified.</summary>
    [HttpPost("calendar/events")]
    [ProducesResponseType<CalendarItemDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateEvent([FromBody] SaveEventRequest request, [FromServices] CreateTeacherEventHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(request, ct)).ToActionResult(this);

    [HttpPut("calendar/events/{id:guid}")]
    [ProducesResponseType<CalendarItemDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateEvent(Guid id, [FromBody] SaveEventRequest request, [FromServices] UpdateTeacherEventHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, request, ct)).ToActionResult(this);

    [HttpDelete("calendar/events/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteEvent(Guid id, [FromServices] DeleteTeacherEventHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(HttpContext);
    }

    // ---------- Progress ----------

    /// <summary>
    /// The competency matrix of a class (or every class): grammar topics for Arabic teachers, otherwise the graded
    /// assignments; basis=Grammar or basis=Subjects chooses.
    /// </summary>
    [HttpGet("progress")]
    [ProducesResponseType<TeacherProgressDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Progress([FromQuery] Guid? classId, [FromQuery] string? basis, [FromServices] GetTeacherProgressHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(classId, basis, ct)).ToActionResult(this);

    /// <summary>Weekly trends of one of the teacher's classes (or all of them) from..to (yyyy-MM-dd, the last 12 weeks by default).</summary>
    [HttpGet("progress/trends")]
    [ProducesResponseType<JuniorHub.Application.Reports.TrendsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ProgressTrends(
        [FromQuery] Guid? classId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromServices] JuniorHub.Application.Reports.GetTeacherTrendsHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(classId, from, to, ct)).ToActionResult(this);

    /// <summary>The class report as an Excel file: Summary, Trends, Students and Assignments (lang=en|ar).</summary>
    [HttpGet("progress/export")]
    [Produces(JuniorHub.Application.Common.Xlsx.XlsxWriter.ContentType, "application/problem+json")]
    public async Task<IActionResult> ExportProgress(
        [FromQuery] Guid? classId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? lang,
        [FromServices] JuniorHub.Application.Reports.ExportTeacherReportHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(classId, from, to, lang, ct)).ToFileResult(this);

    // ---------- Nudges ----------

    /// <summary>Kind: Reminder (optionally about assignmentId), Hint, Parent or Certificate; the student is notified.</summary>
    [HttpPost("students/{studentId:guid}/nudge")]
    [ProducesResponseType<NudgeResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Nudge(Guid studentId, [FromBody] NudgeRequest request, [FromServices] NudgeStudentHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(studentId, request, ct)).ToActionResult(this);

    // ---------- Settings ----------

    [HttpGet("settings")]
    [ProducesResponseType<TeacherSettingsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Settings([FromServices] GetTeacherSettingsHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    /// <summary>The booking link, the office and the notification switches; null fields stay as they are. 409 BOOKING_LINK_TAKEN.</summary>
    [HttpPut("settings")]
    [ProducesResponseType<TeacherSettingsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateSettings([FromBody] UpdateTeacherSettingsRequest request, [FromServices] UpdateTeacherSettingsHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(request, ct)).ToActionResult(this);

    /// <summary>Changes the password with the current one; other devices are signed out. 400 CURRENT_PASSWORD_WRONG or SAME_PASSWORD.</summary>
    [EnableRateLimiting(RateLimits.Auth)]
    [HttpPut("password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, [FromServices] ChangePasswordHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(request, RefreshCookie.Read(Request) is not null, ct);
        if (!result.IsSuccess) return result.Error!.ToProblem(HttpContext);
        if (result.Value!.RefreshToken is { } refreshToken) RefreshCookie.Write(Response, refreshToken);
        return NoContent();
    }
}
