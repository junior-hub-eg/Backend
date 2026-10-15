using JuniorHub.Application.Abstractions;

namespace JuniorHub.Api.Http;

/// <summary>
/// The "Remember me" refresh token cookie (FR-AUTH-02): httpOnly, Secure, SameSite=Strict, sent only to the auth endpoints.
/// </summary>
internal static class RefreshCookie
{
    public const string Name = "jh_refresh";
    private const string Path = "/api/v1/auth";

    public static string? Read(HttpRequest request) => request.Cookies[Name];

    public static void Write(HttpResponse response, RefreshToken token) =>
        response.Cookies.Append(Name, token.Token, Options(token.ExpiresUtc));

    public static void Delete(HttpResponse response) =>
        response.Cookies.Delete(Name, Options(expires: null));

    private static CookieOptions Options(DateTime? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = Path,
        Expires = expires,
        IsEssential = true,
    };
}
