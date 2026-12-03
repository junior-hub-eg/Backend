using JuniorHub.Api.Http;
using JuniorHub.Application.Interns;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>Interns: the student's squad, its active sprint, the task board and the school leaderboard (US-31 to US-35).</summary>
[ApiController]
[Route("api/v1/interns")]
public sealed class InternsController : ControllerBase
{
    /// <summary>Whether the Internship is open: in a squad, or the level in focus is finished, with the progress to it.</summary>
    [HttpGet("access")]
    [ProducesResponseType<InternshipAccessDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Access([FromServices] GetInternshipAccessHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>
    /// Join a squad of students of the same level from other tracks, or a new one with a random project for that level.
    /// 409 LEVEL_NOT_COMPLETE before the level is finished, ALREADY_IN_SQUAD in a squad.
    /// </summary>
    [HttpPost("squad/join")]
    [ProducesResponseType<SquadResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Join([FromServices] JoinSquadHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Your project: InProgress, InReview or Completed, who submitted, and the monitor's reviews.</summary>
    [HttpGet("project")]
    [ProducesResponseType<ProjectStatusDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Project([FromServices] GetProjectStatusHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>The use cases of the squad's project, written by the admin; empty until the project is revealed.</summary>
    [HttpGet("project/use-cases")]
    [ProducesResponseType<IReadOnlyList<JuniorHub.Application.Admin.UseCaseDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UseCases([FromServices] JuniorHub.Application.Admin.GetMyUseCasesHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>"I submitted my work" (a link shared, every own task Done). The last member sends the project to the monitor.</summary>
    [HttpPost("project/submit")]
    [ProducesResponseType<ProjectStatusDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Submit([FromServices] SubmitWorkHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Take your submission back while the squad is still working.</summary>
    [HttpDelete("project/submit")]
    [ProducesResponseType<ProjectStatusDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Withdraw([FromServices] WithdrawSubmissionHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Send your task to Review with the link to your work and a screenshot (multipart: url, screenshot).</summary>
    [HttpPost("tasks/{id:guid}/evidence")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 6 * 1024 * 1024)]
    [ProducesResponseType<MoveTaskResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SendEvidence(Guid id, [FromServices] SubmitTaskEvidenceHandler handler, CancellationToken cancellationToken)
    {
        var form = Request.HasFormContentType ? await Request.ReadFormAsync(cancellationToken) : null;
        var file = form?.Files.GetFile("screenshot");
        var upload = file is null ? null : new EvidenceUpload(file.FileName, file.Length, file.OpenReadStream);
        return (await handler.HandleAsync(id, form?["url"].ToString(), upload, cancellationToken)).ToActionResult(this);
    }

    /// <summary>A task's screenshot, from the signed link the board gives.</summary>
    [HttpGet("tasks/{id:guid}/evidence-image")]
    [Microsoft.AspNetCore.Authorization.AllowAnonymous]
    public async Task<IActionResult> EvidenceImage(
        Guid id, [FromQuery] long exp, [FromQuery] string? sig, [FromServices] OpenTaskEvidenceHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, exp, sig, cancellationToken);
        if (!result.IsSuccess) return result.Error!.ToProblem(HttpContext);
        Response.Headers["Cache-Control"] = "private, max-age=3600";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(result.Value.Content, result.Value.ContentType);
    }

    /// <summary>Students no longer write tasks (1 Dec 2026): 403 TASKS_BY_MENTOR.</summary>
    [HttpPost("tasks")]
    [ProducesResponseType<TaskDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateTask(
        [FromBody] CreateTaskRequest request, [FromServices] CreateTaskHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>The squad, its project and members (first name, photo, role).</summary>
    [HttpGet("squad")]
    [ProducesResponseType<SquadResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Squad([FromServices] GetSquadHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>The session page: every member with the links their role shares (Figma, GitHub, LiveSite, Api, Demo, TestReport, Standup, Grooming) and Ready.</summary>
    [HttpGet("squad/links")]
    [ProducesResponseType<SquadLinksResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Links([FromServices] GetWorkLinksHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Marks your task blocked with what stops you; your monitor is told (phase D).</summary>
    [HttpPost("tasks/{id:guid}/block")]
    [ProducesResponseType<TaskBlockDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Block(Guid id, [FromBody] BlockTaskRequest request, [FromServices] BlockTaskHandler handler, CancellationToken cancellationToken) =>
        (await handler.BlockAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>Clears the block on your task.</summary>
    [HttpDelete("tasks/{id:guid}/block")]
    [ProducesResponseType<TaskBlockDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Unblock(Guid id, [FromServices] BlockTaskHandler handler, CancellationToken cancellationToken) =>
        (await handler.UnblockAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Your leave requests, newest first (phase D).</summary>
    [HttpGet("leave")]
    [ProducesResponseType<IReadOnlyList<LeaveRequestDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Leaves([FromServices] StudentLeaveHandler handler, CancellationToken cancellationToken) =>
        (await handler.ListAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Ask for days off (up to 14); your monitor answers. Approved, your deadlines move later by its length.</summary>
    [HttpPost("leave")]
    [ProducesResponseType<LeaveRequestDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AskLeave([FromBody] LeaveRequestInput request, [FromServices] StudentLeaveHandler handler, CancellationToken cancellationToken) =>
        (await handler.AskAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>Withdraw a leave request not answered yet.</summary>
    [HttpDelete("leave/{id:guid}")]
    public async Task<IActionResult> CancelLeave(Guid id, [FromServices] StudentLeaveHandler handler, CancellationToken cancellationToken) =>
        (await handler.CancelAsync(id, cancellationToken)).ToNoContent(this);

    /// <summary>The squad's demo video and who added it (phase E).</summary>
    [HttpGet("project/demo")]
    [ProducesResponseType<DemoVideoDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Demo([FromServices] DemoVideoHandler handler, CancellationToken cancellationToken) =>
        (await handler.GetAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Add or change the squad's demo video (a https link) while the project is in progress; needed before anyone submits.</summary>
    [HttpPut("project/demo")]
    [ProducesResponseType<DemoVideoDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SetDemo([FromBody] SetDemoVideoRequest request, [FromServices] DemoVideoHandler handler, CancellationToken cancellationToken) =>
        (await handler.SetAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>Your current project's clock: a segment per sprint, filled by its tasks done (phase F).</summary>
    [HttpGet("clock")]
    [ProducesResponseType<ProjectClockDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Clock([FromServices] StudentClockHandler handler, CancellationToken cancellationToken) =>
        (await handler.CurrentAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Every project you were in, newest first; finished ones stay viewable.</summary>
    [HttpGet("projects")]
    [ProducesResponseType<IReadOnlyList<MyProjectDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Projects([FromServices] StudentClockHandler handler, CancellationToken cancellationToken) =>
        (await handler.ProjectsAsync(cancellationToken)).ToActionResult(this);

    /// <summary>The clock of a project you are or were in.</summary>
    [HttpGet("squads/{squadId:guid}/clock")]
    [ProducesResponseType<ProjectClockDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SquadClock(Guid squadId, [FromServices] StudentClockHandler handler, CancellationToken cancellationToken) =>
        (await handler.ClockAsync(squadId, cancellationToken)).ToActionResult(this);

    /// <summary>One sprint of a project you are or were in: what each member did, its delays and reviews.</summary>
    [HttpGet("squads/{squadId:guid}/sprints/{sprintId:guid}")]
    [ProducesResponseType<SprintReportDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SprintReport(Guid squadId, Guid sprintId, [FromServices] StudentClockHandler handler, CancellationToken cancellationToken) =>
        (await handler.SprintAsync(squadId, sprintId, cancellationToken)).ToActionResult(this);

    /// <summary>Your teammates and your own evaluation of each (optional, anonymous: only the monitor and the admin see them).</summary>
    [HttpGet("peer-reviews")]
    [ProducesResponseType<IReadOnlyList<MyPeerReviewDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> PeerReviews([FromServices] StudentPeerReviewHandler handler, CancellationToken cancellationToken) =>
        (await handler.ListAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Rate a teammate from 1 to 5 on teamwork, communication and delivery, with an optional comment; until you submit.</summary>
    [HttpPut("peer-reviews/{studentId:guid}")]
    [ProducesResponseType<MyPeerReviewDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> RatePeer(
        Guid studentId, [FromBody] RatePeerRequest request, [FromServices] StudentPeerReviewHandler handler, CancellationToken cancellationToken) =>
        (await handler.RateAsync(studentId, request, cancellationToken)).ToActionResult(this);

    /// <summary>The squad's code and design activity from GitHub and Figma, with your XP from it today and the daily most.</summary>
    [HttpGet("squad/activity")]
    [ProducesResponseType<SquadWorkActivityDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Activity([FromServices] GetWorkActivityHandler handler, CancellationToken cancellationToken) =>
        (await handler.MineAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Save your own links, one per kind of your role. An empty url removes it.</summary>
    [HttpPut("squad/links")]
    [ProducesResponseType<SquadLinksResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveLinks(
        [FromBody] SaveWorkLinksRequest request, [FromServices] SaveWorkLinksHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>The active sprint: dates, days left, progress %, tasks and story points done of total.</summary>
    [HttpGet("sprint")]
    [ProducesResponseType<SprintResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Sprint([FromServices] GetSprintHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>The active sprint's tasks by status (ToDo, InProgress, Review, Done), with the student's own marked.</summary>
    [HttpGet("tasks")]
    [ProducesResponseType<TaskBoardResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Tasks([FromServices] GetTasksHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Move an own task one step. 403 NOT_TASK_OWNER for someone else's task, 409 INVALID_TRANSITION for a jump.</summary>
    [HttpPatch("tasks/{id:guid}")]
    [ProducesResponseType<MoveTaskResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MoveTask(
        Guid id, [FromBody] MoveTaskRequest request, [FromServices] MoveTaskHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>The school's top 5 squads by sprint progress, plus the student's squad when it is not among them.</summary>
    [HttpGet("leaderboard")]
    [ProducesResponseType<LeaderboardResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Leaderboard([FromServices] GetLeaderboardHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>
    /// The squad competition: a squad of the school's leaderboard in detail (rank, project, members' finished work,
    /// sprint progress and tasks). 404 SQUAD_NOT_ON_BOARD for a squad that is not on the student's board.
    /// </summary>
    [HttpGet("leaderboard/{squadId:guid}")]
    [ProducesResponseType<CompetitorResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Competitor(Guid squadId, [FromServices] GetCompetitorHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(squadId, cancellationToken)).ToActionResult(this);

    /// <summary>
    /// The team page's chats: the squad group (with the monitor), the monitor and each teammate, with unread counts and
    /// last messages. 409 PROJECT_NOT_READY before the project is revealed.
    /// </summary>
    [HttpGet("chat/threads")]
    [ProducesResponseType<ChatThreadsResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ChatThreads([FromServices] GetChatThreadsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>
    /// One chat's last 50 messages, oldest first: the group chat, or the private chat with <paramref name="with"/>.
    /// With <paramref name="before"/> (the first message's sentUtc), the 50 before it. 404 CHAT_NOT_FOUND outside the squad.
    /// </summary>
    [HttpGet("chat/messages")]
    [ProducesResponseType<ChatMessagesResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ChatMessages(
        [FromQuery] Guid? with, [FromQuery] DateTime? before, [FromServices] GetChatMessagesHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(with, before, cancellationToken)).ToActionResult(this);

    /// <summary>Send a message (1 to 1000 characters) to the squad (no <c>with</c>) or privately; open pages get "ChatMessage".</summary>
    [HttpPost("chat/messages")]
    [ProducesResponseType<ChatMessageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SendChatMessage(
        [FromBody] SendChatMessageRequest request, [FromServices] SendChatMessageHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>Mark a chat read up to now.</summary>
    [HttpPost("chat/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkChatRead(
        [FromBody] MarkChatReadRequest request, [FromServices] MarkChatReadHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request, cancellationToken);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(HttpContext);
    }
}
