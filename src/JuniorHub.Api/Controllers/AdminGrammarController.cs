using JuniorHub.Api.Http;
using JuniorHub.Application.TeachingAi;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// The admin's side of the grammar coach (Grammar Coach user stories US-01 and US-14, 26 Oct 2026): the topic list
/// (add, edit, hide, order) and what teachers corrected in the AI's parsing.
/// </summary>
[ApiController]
[Route("api/v1/admin/grammar")]
[Authorize(Roles = "Admin")]
[AllowWithoutTrack]
public sealed class AdminGrammarController : ControllerBase
{
    /// <summary>Every topic, hidden ones too, with how many students practise or mastered it.</summary>
    [HttpGet("topics")]
    [ProducesResponseType<IReadOnlyList<AdminGrammarTopicDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Topics([FromServices] GetAdminGrammarTopicsHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    /// <summary>A new topic at the end of the list; returns the whole list. 409 TOPIC_EXISTS.</summary>
    [HttpPost("topics")]
    [ProducesResponseType<IReadOnlyList<AdminGrammarTopicDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Create([FromBody] SaveGrammarTopicRequest request, [FromServices] CreateGrammarTopicHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(request, ct)).ToActionResult(this);

    /// <summary>Edits a topic (null fields stay); isActive=false hides it from students and keeps their progress.</summary>
    [HttpPut("topics/{id:guid}")]
    [ProducesResponseType<IReadOnlyList<AdminGrammarTopicDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, [FromBody] SaveGrammarTopicRequest request, [FromServices] UpdateGrammarTopicHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, request, ct)).ToActionResult(this);

    /// <summary>Every topic id once, in the new order.</summary>
    [HttpPut("topics/order")]
    [ProducesResponseType<IReadOnlyList<AdminGrammarTopicDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Reorder([FromBody] ReorderGrammarTopicsRequest request, [FromServices] ReorderGrammarTopicsHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(request, ct)).ToActionResult(this);

    /// <summary>Teachers' corrections of the AI's parsing: totals, the most common AI mistakes and the latest 50.</summary>
    [HttpGet("corrections")]
    [ProducesResponseType<GrammarCorrectionsReportDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Corrections([FromServices] GetGrammarCorrectionsHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);
}
