using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Students;
using Microsoft.AspNetCore.Authorization;
using JuniorHub.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc.Filters;

namespace JuniorHub.Api.Http;

/// <summary>An endpoint a student can use before they have a track: sign-in, the profile, Find your track and the interview.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AllowWithoutTrackAttribute : Attribute;

/// <summary>
/// A new student starts with Find your track: every other student endpoint answers 403 TRACK_REQUIRED until they have
/// a track in focus. Applies to all controllers, so a new endpoint is locked unless it says otherwise.
/// </summary>
public sealed class RequireTrackFilter(ICurrentStudent currentStudent, IStudentRepository students) : IAsyncActionFilter
{
    public static readonly Error TrackRequired = new(
        "TRACK_REQUIRED", "Find your track first: take the AI interview or choose a track.", ErrorType.Forbidden);

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var metadata = context.ActionDescriptor.EndpointMetadata;
        var open = metadata.OfType<IAllowAnonymous>().Any() || metadata.OfType<AllowWithoutTrackAttribute>().Any();
        // Only students need a track; a mentor's account has none.
        if (!open && context.HttpContext.User.IsInRole(JwtClaims.StudentRole)
            && !await students.HasActiveTrackAsync(currentStudent.Id, context.HttpContext.RequestAborted))
        {
            context.Result = TrackRequired.ToProblem(context.HttpContext);
            return;
        }

        await next();
    }
}
