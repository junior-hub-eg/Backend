namespace JuniorHub.Application.Abstractions;

/// <summary>
/// Where the current request comes from (security log, 26 Oct 2026). Empty outside a request. A sign-in stores who
/// signed in, so the admin audit log can name them before the access token exists.
/// </summary>
public interface IRequestInfo
{
    string? Ip { get; }
    string? UserAgent { get; }

    SignedInActor? SignedIn { get; set; }
}

public sealed record SignedInActor(Guid Id, string FullName, string Role);
