using JuniorHub.Application.Teachers;
using JuniorHub.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc.Filters;

namespace JuniorHub.Api.Http;

/// <summary>The teacher in the access token, or the teacher an admin is looking at (<see cref="ViewAsTeacherAttribute"/>).</summary>
internal sealed class HttpCurrentTeacher(IHttpContextAccessor accessor) : ICurrentTeacher
{
    public const string ViewedTeacherKey = "JuniorHub.ViewedTeacher";

    public bool IsAdminView => accessor.HttpContext?.Items[ViewedTeacherKey] is Guid;

    public Guid Id =>
        accessor.HttpContext?.Items[ViewedTeacherKey] is Guid viewed
            ? viewed
            : Guid.TryParse(accessor.HttpContext?.User.FindFirst(JwtClaims.Subject)?.Value, out var id)
                ? id
                : throw new InvalidOperationException("No signed-in teacher. The endpoint must require the Teacher role.");
}

/// <summary>
/// Admin pages that show a teacher's own pages (27 Oct 2026): the teacher handlers run for the teacher in the route's
/// teacherId. Only for admin-only controllers.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
internal sealed class ViewAsTeacherAttribute : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (context.RouteData.Values.TryGetValue("teacherId", out var raw) && Guid.TryParse(raw?.ToString(), out var teacherId))
            context.HttpContext.Items[HttpCurrentTeacher.ViewedTeacherKey] = teacherId;
    }
}
