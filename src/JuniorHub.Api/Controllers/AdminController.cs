using JuniorHub.Api.Http;
using JuniorHub.Application.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// The admin pages (23 Oct 2026): dashboard, students, squads, mentors and tracks. Only the Admin account, which signs in on
/// api/v1/auth/admin/login, can use them.
/// </summary>
[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = AdminRole)]
[AllowWithoutTrack]
public sealed class AdminController : ControllerBase
{
    private const string AdminRole = "Admin";

    /// <summary>The dashboard: active students, reviews waiting, squads without a monitor, last 7 days and levels.</summary>
    [HttpGet("overview")]
    [ProducesResponseType<AdminOverviewDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Overview([FromQuery] int? days, [FromServices] GetAdminOverviewHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken, days)).ToActionResult(this);

    /// <summary>Every student with the track in focus, the current squad and a status.</summary>
    [HttpGet("students")]
    [ProducesResponseType<IReadOnlyList<AdminStudentDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Students([FromServices] GetAdminStudentsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>One student's profile, with the tracks they learn and their mentor in each.</summary>
    [HttpGet("students/{id:guid}")]
    [ProducesResponseType<AdminStudentDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Student(Guid id, [FromServices] GetAdminStudentHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Gives the student another mentor in the mentor's track (a track the student learns).</summary>
    [HttpPut("students/{id:guid}/mentor")]
    [ProducesResponseType<AdminStudentDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ChangeStudentMentor(
        Guid id, [FromBody] ChangeStudentMentorRequest request, [FromServices] ChangeStudentMentorHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>Every squad with its monitor, progress and seats.</summary>
    [HttpGet("squads")]
    [ProducesResponseType<IReadOnlyList<AdminSquadDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Squads([FromServices] GetAdminSquadsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Sets the mentor who monitors the squad.</summary>
    [HttpPut("squads/{id:guid}/monitor")]
    [ProducesResponseType<AdminSquadDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SetMonitor(
        Guid id, [FromBody] SetSquadMonitorRequest request, [FromServices] SetSquadMonitorHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>Every mentor with students and squads, and the mentors' stats.</summary>
    [HttpGet("mentors")]
    [ProducesResponseType<AdminMentorsPageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Mentors([FromServices] GetAdminMentorsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    [HttpGet("mentors/{id:guid}")]
    [ProducesResponseType<AdminMentorDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Mentor(Guid id, [FromServices] GetAdminMentorHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Adds a mentor with a login account.</summary>
    [HttpPost("mentors")]
    [ProducesResponseType<AdminMentorDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateMentor(
        [FromBody] CreateMentorRequest request, [FromServices] CreateMentorHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>Activates or deactivates a mentor.</summary>
    [HttpPatch("mentors/{id:guid}")]
    [ProducesResponseType<AdminMentorDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateMentor(
        Guid id, [FromBody] UpdateMentorRequest request, [FromServices] UpdateMentorHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>The admins, owner first. Only the owner (the admin from the server settings) can see them.</summary>
    [HttpGet("admins")]
    [ProducesResponseType<IReadOnlyList<AdminAccountDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Admins([FromServices] GetAdminsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Adds an admin. Only the owner can; this is the only way to become an admin.</summary>
    [HttpPost("admins")]
    [ProducesResponseType<AdminAccountDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateAdmin(
        [FromBody] CreateAdminRequest request, [FromServices] CreateAdminHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>Mentors and teachers who signed up and wait for approval, oldest first.</summary>
    [HttpGet("approvals")]
    [ProducesResponseType<IReadOnlyList<AdminApprovalDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Approvals([FromServices] GetApprovalsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Accepts a sign-up: the account becomes active (a mentor is shown to students) and the person is emailed.</summary>
    [HttpPost("approvals/{id:guid}/approve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Approve(Guid id, [FromServices] ApproveSignupHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(HttpContext);
    }

    /// <summary>Turns down a sign-up: the account cannot sign in and the person is emailed with the reason.</summary>
    [HttpPost("approvals/{id:guid}/reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Reject(
        Guid id, [FromBody] RejectSignupRequest? request, [FromServices] RejectSignupHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, request ?? new RejectSignupRequest(null), cancellationToken);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(HttpContext);
    }

    /// <summary>Reports &amp; Analytics for the last week, month or year (period=week|month|year, month by default).</summary>
    [HttpGet("reports")]
    [ProducesResponseType<AdminReportDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Reports([FromQuery] string? period, [FromServices] GetAdminReportHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(period, cancellationToken)).ToActionResult(this);

    /// <summary>Weekly trends of the platform (or one track's students) from..to (yyyy-MM-dd, the last 12 weeks by default), with the previous window.</summary>
    [HttpGet("reports/trends")]
    [ProducesResponseType<JuniorHub.Application.Reports.TrendsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ReportTrends(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? trackCode,
        [FromServices] JuniorHub.Application.Reports.GetAdminTrendsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(from, to, trackCode, cancellationToken)).ToActionResult(this);

    /// <summary>The report as an Excel file: Summary, Trends, Tracks, Squads, Mentors and System (lang=en|ar).</summary>
    [HttpGet("reports/export")]
    [Produces(JuniorHub.Application.Common.Xlsx.XlsxWriter.ContentType, "application/problem+json")]
    public async Task<IActionResult> ExportReport(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? trackCode, [FromQuery] string? lang,
        [FromServices] JuniorHub.Application.Reports.ExportAdminReportHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(from, to, trackCode, lang, cancellationToken)).ToFileResult(this);

    /// <summary>System Settings.</summary>
    [HttpGet("settings")]
    [ProducesResponseType<JuniorHub.Application.Platform.PlatformSettingsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Settings(
        [FromServices] JuniorHub.Application.Platform.GetPlatformSettingsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Saves System Settings. Maintenance mode, registration and notifications take effect at once.</summary>
    [HttpPut("settings")]
    [ProducesResponseType<JuniorHub.Application.Platform.PlatformSettingsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveSettings(
        [FromBody] JuniorHub.Application.Platform.UpdatePlatformSettingsRequest request,
        [FromServices] JuniorHub.Application.Platform.UpdatePlatformSettingsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>Every track with students, squads and progress, and the tracks' stats.</summary>
    [HttpGet("tracks")]
    [ProducesResponseType<AdminTracksPageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Tracks([FromServices] GetAdminTracksHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Assignments &amp; Submissions overview and metrics for admin.</summary>
    [HttpPost("tracks")]
    [ProducesResponseType<AdminTrackDto>(
    StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateTrack(
    [FromBody] CreateAdminTrackRequest request,
    [FromServices] CreateAdminTrackHandler handler,
    CancellationToken cancellationToken) =>
    (await handler.HandleAsync(request, cancellationToken))
        .ToActionResult(this);
    [HttpPut("tracks/{id:guid}")]
    [ProducesResponseType<AdminTrackDto>(
    StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateTrack(
    Guid id,
    [FromBody] UpdateAdminTrackRequest request,
    [FromServices] UpdateAdminTrackHandler handler,
    CancellationToken cancellationToken) =>
    (await handler.HandleAsync(id, request, cancellationToken))
        .ToActionResult(this);
    [HttpDelete("tracks/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteTrack(
    Guid id,
    [FromServices] DeleteAdminTrackHandler handler,
    CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : result.Error!.ToProblem(HttpContext);
    }
    [HttpGet("submissions")]
    [ProducesResponseType<JuniorHub.Application.Admin.AdminSubmissionsOverviewDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Submissions(
        [FromQuery] string? status,
        [FromQuery] string? track,
        [FromQuery] int page = 1,
        [FromServices] JuniorHub.Application.Admin.GetAdminSubmissionsHandler handler = null!,
        CancellationToken cancellationToken = default) =>
        (await handler.HandleAsync(status, track, page, cancellationToken)).ToActionResult(this);

    /// <summary>Submission review detail for admin.</summary>
    [HttpGet("submissions/{id:guid}")]
    [ProducesResponseType<JuniorHub.Application.Admin.AdminSubmissionDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SubmissionDetail(
        Guid id,
        [FromServices] JuniorHub.Application.Admin.GetAdminSubmissionDetailHandler handler = null!,
        CancellationToken cancellationToken = default) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>What the signed-in admin's role may do in each module, so the pages can hide what it cannot.</summary>
    [HttpGet("me/permissions")]
    [ProducesResponseType<MyAdminPermissionsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MyPermissions([FromServices] GetMyAdminPermissionsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>List user roles and permission matrix.</summary>
    [HttpGet("roles")]
    [ProducesResponseType<IReadOnlyList<JuniorHub.Application.Admin.AdminRoleDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Roles(
        [FromServices] JuniorHub.Application.Admin.GetAdminRolesHandler handler = null!,
        CancellationToken cancellationToken = default) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Create a new role with permissions.</summary>
    [HttpPost("roles")]
    [ProducesResponseType<JuniorHub.Application.Admin.AdminRoleDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateRole(
        [FromBody] JuniorHub.Application.Admin.CreateRoleRequest request,
        [FromServices] JuniorHub.Application.Admin.CreateAdminRoleHandler handler = null!,
        CancellationToken cancellationToken = default) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>Update an existing role's permissions and name.</summary>
    [HttpPut("roles/{id:guid}")]
    [ProducesResponseType<JuniorHub.Application.Admin.AdminRoleDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateRole(
        Guid id,
        [FromBody] JuniorHub.Application.Admin.UpdateRoleRequest request,
        [FromServices] JuniorHub.Application.Admin.UpdateAdminRoleHandler handler = null!,
        CancellationToken cancellationToken = default) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>Delete a custom role.</summary>
    [HttpDelete("roles/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteRole(
        Guid id,
        [FromServices] JuniorHub.Application.Admin.DeleteAdminRoleHandler handler = null!,
        CancellationToken cancellationToken = default)
    {
        var result = await handler.HandleAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(HttpContext);
    }

    /// <summary>Assign a role to a user account.</summary>
    [HttpPut("users/{id:guid}/role")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> AssignUserRole(
        Guid id,
        [FromBody] JuniorHub.Application.Admin.AssignUserRoleRequest request,
        [FromServices] JuniorHub.Application.Admin.AssignUserRoleHandler handler = null!,
        CancellationToken cancellationToken = default)
    {
        var result = await handler.HandleAsync(id, request, cancellationToken);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(HttpContext);
    }
    /// <summary>Moves a student to another squad within the same school.</summary>
    [HttpPut("students/{id:guid}/squad")]
    [ProducesResponseType<AdminStudentDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ChangeStudentSquad(
        Guid id,
        [FromBody] ChangeStudentSquadRequest request,
        [FromServices] ChangeStudentSquadHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken))
            .ToActionResult(this);
    /// <summary>Gets a squad's details, members and individual task progress.</summary>
    [HttpGet("squads/{id:guid}")]
    [ProducesResponseType<AdminSquadDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Squad(
        Guid id,
        [FromServices] GetAdminSquadHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken))
            .ToActionResult(this);
    [HttpPost("squads")]
    [ProducesResponseType<AdminSquadDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateSquad(
    [FromBody] CreateAdminSquadRequest request,
    [FromServices] CreateAdminSquadHandler handler,
    CancellationToken cancellationToken) =>
    (await handler.HandleAsync(request, cancellationToken))
        .ToActionResult(this);
    [HttpPut("squads/{id:guid}")]
    [ProducesResponseType<AdminSquadDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateSquad(
    Guid id,
    [FromBody] UpdateAdminSquadRequest request,
    [FromServices] UpdateAdminSquadHandler handler,
    CancellationToken cancellationToken) =>
    (await handler.HandleAsync(id, request, cancellationToken))
        .ToActionResult(this);
    [HttpDelete("squads/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteSquad(
    Guid id,
    [FromServices] DeleteAdminSquadHandler handler,
    CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : result.Error!.ToProblem(HttpContext);
    }
    [HttpGet("squads/{id:guid}/available-students")]
    [ProducesResponseType<IReadOnlyList<AdminAvailableSquadStudentDto>>(
    StatusCodes.Status200OK)]
    public async Task<IActionResult> AvailableSquadStudents(
    Guid id,
    [FromServices] GetAdminSquadAvailableStudentsHandler handler,
    CancellationToken cancellationToken) =>
    (await handler.HandleAsync(id, cancellationToken))
        .ToActionResult(this);
    [HttpPost("squads/{id:guid}/students")]
    [ProducesResponseType<AdminSquadDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AddSquadStudent(
    Guid id,
    [FromBody] AddStudentToSquadRequest request,
    [FromServices] AddAdminSquadStudentHandler handler,
    CancellationToken cancellationToken) =>
    (await handler.HandleAsync(id, request, cancellationToken))
        .ToActionResult(this);
    [HttpDelete("squads/{id:guid}/students/{studentId:guid}")]
    [ProducesResponseType<AdminSquadDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> RemoveSquadStudent(
    Guid id,
    Guid studentId,
    [FromServices] RemoveAdminSquadStudentHandler handler,
    CancellationToken cancellationToken) =>
    (await handler.HandleAsync(id, studentId, cancellationToken))
        .ToActionResult(this);
    /// <summary>Gets the students currently assigned to a mentor.</summary>
    [HttpGet("mentors/{id:guid}/students")]
    [ProducesResponseType<IReadOnlyList<AdminMentorStudentDto>>(
        StatusCodes.Status200OK)]
    public async Task<IActionResult> MentorStudents(
        Guid id,
        [FromServices] GetAdminMentorStudentsHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken))
            .ToActionResult(this);

    /// <summary>Gets active students who can be assigned to this mentor.</summary>
    [HttpGet("mentors/{id:guid}/available-students")]
    [ProducesResponseType<IReadOnlyList<AdminAvailableMentorStudentDto>>(
        StatusCodes.Status200OK)]
    public async Task<IActionResult> AvailableMentorStudents(
        Guid id,
        [FromServices] GetAdminAvailableMentorStudentsHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken))
            .ToActionResult(this);

    /// <summary>Assigns a student who has no current mentor for this track.</summary>
    [HttpPost("mentors/{id:guid}/students")]
    [ProducesResponseType<AdminMentorStudentDto>(
        StatusCodes.Status200OK)]
    public async Task<IActionResult> AssignMentorStudent(
        Guid id,
        [FromBody] AssignStudentToMentorRequest request,
        [FromServices] AssignStudentToMentorHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken))
            .ToActionResult(this);
}

