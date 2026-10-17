using JuniorHub.Application.Abstractions;
using JuniorHub.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Http;

/// <summary>
/// A broken business rule becomes a 409 with its code; anything else a 500 with a plain message.
/// No stack trace or exception text ever reaches the student (NFR-10).
/// </summary>
internal sealed class ExceptionHandler(IProblemDetailsService problemDetails, ILogger<ExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var (status, code, title) = exception switch
        {
            DomainException domain => (StatusCodes.Status409Conflict, domain.Code, domain.Message),
            EmailDeliveryException => (StatusCodes.Status503ServiceUnavailable, "EMAIL_NOT_SENT",
                "We couldn't send the email right now. Please try again in a minute."),
            _ => (StatusCodes.Status500InternalServerError, "UNEXPECTED_ERROR", "Something went wrong. Please try again."),
        };

        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);

        context.Response.StatusCode = status;
        var problem = new ProblemDetails { Status = status, Title = title, Instance = context.Request.Path };
        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = context.TraceIdentifier;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = problem, Exception = exception });
    }
}
