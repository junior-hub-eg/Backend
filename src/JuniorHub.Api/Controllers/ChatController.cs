using JuniorHub.Api.Http;
using JuniorHub.Application.Chat;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// The one chat of every dashboard (27 Oct 2026): anyone on the platform can message anyone, with text, stickers, pictures
/// and files. Squads and classes have their conversation, and every user has one with the admins (technical support). New
/// messages arrive live on /hubs/live as "ConversationMessage" (ConversationMessageEvent).
/// </summary>
[ApiController]
[Route("api/v1/chat")]
[Authorize(Roles = "Student,Mentor,Teacher,Admin")]
[AllowWithoutTrack]
public sealed class ChatController : ControllerBase
{
    private const long UploadLimit = ChatFileRules.MaxFiles * ChatFileRules.MaxFileBytes + 1024 * 1024;

    /// <summary>The person's conversations, newest activity first, with unread counts and the last message.</summary>
    [HttpGet("conversations")]
    [ProducesResponseType<IReadOnlyList<ConversationDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Conversations([FromServices] GetConversationsHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    [HttpGet("conversations/{id:guid}")]
    [ProducesResponseType<ConversationDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Conversation(Guid id, [FromServices] GetConversationHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, ct)).ToActionResult(this);

    /// <summary>Starts (or opens) the conversation with one person.</summary>
    [HttpPost("conversations/direct")]
    [ProducesResponseType<ConversationDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Direct([FromBody] StartDirectRequest request, [FromServices] StartDirectHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(request, ct)).ToActionResult(this);

    [HttpPost("conversations/group")]
    [ProducesResponseType<ConversationDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Group([FromBody] CreateGroupRequest request, [FromServices] CreateGroupHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(request, ct)).ToActionResult(this);

    /// <summary>The person's conversation with the admins; the replies to broadcasts go here.</summary>
    [HttpPost("conversations/support")]
    [ProducesResponseType<ConversationDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Support([FromServices] GetSupportHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    /// <summary>A page of messages, oldest first; for older ones pass before = the first message's createdUtc.</summary>
    [HttpGet("conversations/{id:guid}/messages")]
    [ProducesResponseType<ChatPageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Messages(
        Guid id, [FromQuery] DateTime? before, [FromQuery] int? take, [FromServices] GetChatMessagesHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, before?.ToUniversalTime(), take, ct)).ToActionResult(this);

    /// <summary>Sends text or a sticker (stickerCode: one of the cartoon avatars, e.g. "girl-1-happy").</summary>
    [HttpPost("conversations/{id:guid}/messages")]
    [ProducesResponseType<ConversationMessageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Send(Guid id, [FromBody] SendConversationMessageRequest request, [FromServices] SendChatMessageHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, request, null, ct)).ToActionResult(this);

    /// <summary>
    /// Sends up to 5 files with an optional caption (multipart/form-data: files, text, replyToId). Pictures (jpg, png, webp,
    /// gif) up to 5 MB; PDF, Office, text, csv and zip files up to 10 MB.
    /// </summary>
    [HttpPost("conversations/{id:guid}/files")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(UploadLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = UploadLimit)]
    [ProducesResponseType<ConversationMessageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SendFiles(
        Guid id, [FromForm] string? text, [FromForm] Guid? replyToId, [FromServices] SendChatMessageHandler handler, CancellationToken ct)
    {
        var uploads = Request.Form.Files.Select(f => new ChatUpload(f.FileName, f.ContentType, f.Length, f.OpenReadStream)).ToList();
        return (await handler.HandleAsync(id, new SendConversationMessageRequest(text, null, replyToId), uploads, ct)).ToActionResult(this);
    }

    [HttpPost("conversations/{id:guid}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Read(Guid id, [FromServices] MarkConversationReadHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(HttpContext);
    }

    /// <summary>The numbers on the top bar's chat button.</summary>
    [HttpGet("unread")]
    [ProducesResponseType<ChatUnreadDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Unread([FromServices] GetChatUnreadHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    /// <summary>Anyone to message, by name or email; role narrows to student, mentor, teacher or admin.</summary>
    [HttpGet("people")]
    [ProducesResponseType<IReadOnlyList<ChatContactDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> People([FromQuery] string? q, [FromQuery] string? role, [FromServices] SearchChatPeopleHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(q, role, ct)).ToActionResult(this);

    /// <summary>The sender (or an admin) deletes a message; it shows as deleted.</summary>
    [HttpDelete("messages/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, [FromServices] DeleteChatMessageHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(HttpContext);
    }

    /// <summary>Reports a message to the admins.</summary>
    [HttpPost("messages/{id:guid}/report")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Report(Guid id, [FromBody] ReportChatMessageRequest request, [FromServices] ReportChatMessageHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, request, ct);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(HttpContext);
    }

    /// <summary>A file of a message, by the signed link in its attachment (it works in an img src); download=true saves it.</summary>
    [HttpGet("attachments/{id:guid}")]
    [AllowAnonymous]
    public async Task<IActionResult> Attachment(
        Guid id, [FromQuery] long exp, [FromQuery] string? sig, [FromQuery] bool download, [FromServices] OpenChatAttachmentHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, exp, sig, ct);
        if (!result.IsSuccess) return result.Error!.ToProblem(HttpContext);
        var file = result.Value!;
        Response.Headers[HeaderNames.CacheControl] = "private, max-age=3600";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        // Only pictures open in the page; every other file is downloaded.
        return download || !file.IsImage
            ? File(file.Content, file.ContentType, file.FileName)
            : File(file.Content, file.ContentType);
    }
}

/// <summary>
/// The admins' side of the chat (27 Oct 2026): broadcasts to everyone or one role, every conversation on the platform to
/// watch, the reported messages (by people, or by the safety check: phone numbers, e-mail addresses, outside links) and
/// deleting messages.
/// </summary>
[ApiController]
[Route("api/v1/admin/chat")]
[Authorize(Roles = "Admin")]
[AllowWithoutTrack]
public sealed class AdminChatController : ControllerBase
{
    /// <summary>The broadcast conversation of an audience: everyone, students, mentors or teachers. Send to it as to any conversation.</summary>
    [HttpPost("broadcasts/{audience}")]
    [ProducesResponseType<ConversationDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Broadcast(string audience, [FromServices] GetBroadcastHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(audience, ct)).ToActionResult(this);

    [HttpGet("reports")]
    [ProducesResponseType<IReadOnlyList<ChatReportDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Reports([FromQuery] bool openOnly, [FromServices] GetChatReportsHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(openOnly, ct)).ToActionResult(this);

    [HttpPost("reports/{id:guid}/resolve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Resolve(Guid id, [FromServices] ResolveChatReportHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(HttpContext);
    }

    /// <summary>Every conversation: kind (direct, group, squad, class, support, broadcast), q (a member's name or e-mail, or the title), flaggedOnly.</summary>
    [HttpGet("conversations")]
    [ProducesResponseType<AdminConversationPageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Conversations(
        [FromQuery] string? kind, [FromQuery] string? q, [FromQuery] bool flaggedOnly, [FromQuery] int? page, [FromQuery] int? take,
        [FromServices] GetAdminConversationsHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(kind, q, flaggedOnly, page, take, ct)).ToActionResult(this);

    [HttpGet("conversations/{id:guid}")]
    [ProducesResponseType<AdminConversationDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Conversation(Guid id, [FromServices] GetAdminConversationHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, ct)).ToActionResult(this);

    /// <summary>Deletes any message (it shows as deleted) and closes its open reports.</summary>
    [HttpDelete("messages/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, [FromServices] DeleteChatMessageHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(HttpContext);
    }

    /// <summary>Runs the safety check on the older messages and flags those with contact details or outside links.</summary>
    [HttpPost("scan")]
    [ProducesResponseType<ChatScanDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Scan([FromServices] ScanChatHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    /// <summary>Any conversation's messages, for a report.</summary>
    [HttpGet("conversations/{id:guid}/messages")]
    [ProducesResponseType<ChatPageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Messages(
        Guid id, [FromQuery] DateTime? before, [FromQuery] int? take, [FromServices] GetAdminChatMessagesHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, before?.ToUniversalTime(), take, ct)).ToActionResult(this);
}
