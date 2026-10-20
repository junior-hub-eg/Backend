using JuniorHub.Api.Http;
using JuniorHub.Application.Common;
using JuniorHub.Application.Discovery;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>Track Discovery: the AI voice interview that recommends the top 3 tracks with a level each (US-07 to US-14).</summary>
[ApiController]
[Route("api/v1/discovery/interviews")]
[AllowWithoutTrack]
public sealed class DiscoveryController : ControllerBase
{
    /// <summary>Start an interview and get question 1, or resume the one in progress. startAgain abandons it and starts over.</summary>
    [HttpPost]
    [ProducesResponseType<StartInterviewResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<StartInterviewResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Start(
        [FromBody] StartInterviewRequest? request, [FromServices] StartInterviewHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request ?? new StartInterviewRequest(), cancellationToken);
        if (!result.IsSuccess) return result.Error!.ToProblem(HttpContext);
        return result.Value!.Resumed ? Ok(result.Value) : StatusCode(StatusCodes.Status201Created, result.Value);
    }

    /// <summary>The interview in progress, the latest result, or none (what Courses shows on opening).</summary>
    [HttpGet("current")]
    [ProducesResponseType<CurrentDiscoveryResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Current([FromServices] GetCurrentDiscoveryHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>
    /// Answer the current question. Voice: multipart/form-data with orderIndex and audio (webm, ogg, wav, mp4 or mpeg, up to
    /// 10 MB). Typed: JSON { orderIndex, text }. The audio is never stored (BR-05).
    /// </summary>
    [HttpPost("{id:guid}/answers")]
    [Consumes("application/json", "multipart/form-data")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    [ProducesResponseType<SubmitAnswerResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Answer(Guid id, [FromServices] SubmitAnswerHandler handler, CancellationToken cancellationToken)
    {
        var input = await ReadAnswerAsync(cancellationToken);
        if (input is null)
            return Error.Validation(new Dictionary<string, string[]> { ["answer"] = ["Send either a voice answer or a typed answer."] })
                .ToProblem(HttpContext);
        return (await handler.HandleAsync(id, input, cancellationToken)).ToActionResult(this);
    }

    /// <summary>Finish (after 10 answers, at least 5 answers, or 15 minutes) and get the top 3 tracks with a level each.</summary>
    [HttpPost("{id:guid}/finish")]
    [ProducesResponseType<DiscoveryResultResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Finish(Guid id, [FromServices] FinishInterviewHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Abandon the interview in progress.</summary>
    [HttpPost("{id:guid}/abandon")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Abandon(Guid id, [FromServices] AbandonInterviewHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(HttpContext);
    }

    /// <summary>The answer from the form (voice) or the JSON body (typed). The audio is copied into memory only.</summary>
    private async Task<SubmitAnswerInput?> ReadAnswerAsync(CancellationToken cancellationToken)
    {
        if (Request.HasFormContentType)
        {
            var form = await Request.ReadFormAsync(cancellationToken);
            var file = form.Files.GetFile("audio");
            int.TryParse(form["orderIndex"], out var orderIndex);
            if (file is null) return new SubmitAnswerInput(orderIndex, form["text"], null, null);

            using var memory = new MemoryStream((int)Math.Min(file.Length, int.MaxValue));
            await file.CopyToAsync(memory, cancellationToken);
            return new SubmitAnswerInput(orderIndex, null, memory.ToArray(), file.ContentType);
        }

        try
        {
            var body = await Request.ReadFromJsonAsync<TypedAnswer>(cancellationToken);
            return body is null ? null : new SubmitAnswerInput(body.OrderIndex, body.Text, null, null);
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    private sealed record TypedAnswer(int OrderIndex, string? Text);
}
