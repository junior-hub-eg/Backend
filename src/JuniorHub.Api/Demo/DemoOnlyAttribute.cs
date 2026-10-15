using System.Security.Cryptography;
using System.Text;
using JuniorHub.Api.Http;
using JuniorHub.Application.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace JuniorHub.Api.Demo;

/// <summary>
/// FR-VIEW-07, FR-DEMO-03: the endpoint exists only in demo mode (404 otherwise) and needs the demo key.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class DemoOnlyAttribute : Attribute, IAsyncAuthorizationFilter
{
    public Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var options = context.HttpContext.RequestServices.GetRequiredService<IOptions<DemoOptions>>().Value;

        if (!options.Enabled || string.IsNullOrEmpty(options.Key))
        {
            context.Result = new NotFoundResult();
            return Task.CompletedTask;
        }

        var sent = context.HttpContext.Request.Headers[DemoOptions.KeyHeader].ToString();
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(sent), Encoding.UTF8.GetBytes(options.Key)))
        {
            context.Result = new Error("DEMO_KEY_INVALID", "The demo key is missing or wrong.", ErrorType.Unauthorized)
                .ToProblem(context.HttpContext);
        }

        return Task.CompletedTask;
    }
}
