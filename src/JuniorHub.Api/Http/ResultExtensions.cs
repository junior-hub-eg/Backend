using JuniorHub.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Http;

/// <summary>Turns use case errors into RFC 7807 ProblemDetails with a "code" field (JH-SRS §5.1).</summary>
internal static class ResultExtensions
{
    public static IActionResult ToActionResult<T>(this Result<T> result, ControllerBase controller) =>
        result.IsSuccess ? controller.Ok(result.Value) : result.Error!.ToProblem(controller.HttpContext);

    /// <summary>204 on success, for commands that return nothing to show.</summary>
    public static IActionResult ToNoContent<T>(this Result<T> result, ControllerBase controller) =>
        result.IsSuccess ? controller.NoContent() : result.Error!.ToProblem(controller.HttpContext);

    public static IActionResult ToAcceptedResult<T>(this Result<T> result, ControllerBase controller) =>
        result.IsSuccess ? controller.Accepted(result.Value) : result.Error!.ToProblem(controller.HttpContext);

    /// <summary>The file to download on success.</summary>
    public static IActionResult ToFileResult(this Result<JuniorHub.Application.Reports.ReportFile> result, ControllerBase controller) =>
        result.IsSuccess
            ? controller.File(result.Value!.Content, result.Value.ContentType, result.Value.FileName)
            : result.Error!.ToProblem(controller.HttpContext);

    public static IActionResult ToProblem(this Error error, HttpContext context)
    {
        var status = error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Locked => StatusCodes.Status423Locked,
            ErrorType.TooManyRequests => StatusCodes.Status429TooManyRequests,
            ErrorType.Unavailable => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError,
        };

        var problem = new ProblemDetails { Status = status, Title = error.Message, Instance = context.Request.Path };
        problem.Extensions["code"] = error.Code;
        problem.Extensions["traceId"] = context.TraceIdentifier;
        foreach (var (key, value) in error.Details ?? new Dictionary<string, object?>()) problem.Extensions[key] = value;

        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    }
}
