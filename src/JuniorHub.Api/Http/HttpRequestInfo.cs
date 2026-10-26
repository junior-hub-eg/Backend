using JuniorHub.Application.Abstractions;

namespace JuniorHub.Api.Http;

/// <summary>The caller's address (after the forwarded headers) and browser, for the security log.</summary>
internal sealed class HttpRequestInfo(IHttpContextAccessor accessor) : IRequestInfo
{
    public string? Ip => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? UserAgent
    {
        get
        {
            var value = accessor.HttpContext?.Request.Headers.UserAgent.ToString();
            return string.IsNullOrEmpty(value) ? null : value;
        }
    }

    public SignedInActor? SignedIn { get; set; }
}
