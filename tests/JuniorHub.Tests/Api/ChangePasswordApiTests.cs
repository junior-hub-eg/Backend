using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace JuniorHub.Tests.Api;

/// <summary>Settings: change the password with the current one; other devices are signed out, this one is not.</summary>
public sealed class ChangePasswordApiTests
{
    private const string Email = "omar.khaled@juniorhub.demo";
    private const string NewPassword = "Brand-new-pass-7!";

    private static Task<HttpResponseMessage> ChangeAsync(HttpClient client, string token, object body, string? cookie = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/me/password") { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (cookie is not null) request.Headers.Add("Cookie", cookie);
        return client.SendAsync(request);
    }

    private static async Task<string> CodeAsync(HttpResponseMessage response) => (await response.JsonAsync()).GetProperty("code").GetString()!;

    [Fact]
    public async Task Checks_the_current_password_and_rules_then_changes_it()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginForTokenAsync(Email);

        var wrong = await ChangeAsync(client, token, new { currentPassword = "Not-my-pass-1!", newPassword = NewPassword, confirmPassword = NewPassword });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal("CURRENT_PASSWORD_WRONG", await CodeAsync(wrong));

        var weak = await ChangeAsync(client, token, new { currentPassword = ApiFactory.Password, newPassword = "short", confirmPassword = "short" });
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);

        var mismatch = await ChangeAsync(client, token, new { currentPassword = ApiFactory.Password, newPassword = NewPassword, confirmPassword = "Other-pass-9!" });
        Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);

        var same = await ChangeAsync(client, token, new { currentPassword = ApiFactory.Password, newPassword = ApiFactory.Password, confirmPassword = ApiFactory.Password });
        Assert.Equal("SAME_PASSWORD", await CodeAsync(same));

        var changed = await ChangeAsync(client, token, new { currentPassword = ApiFactory.Password, newPassword = NewPassword, confirmPassword = NewPassword });
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.LoginAsync(Email, ApiFactory.Password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.LoginAsync(Email, NewPassword)).StatusCode);
    }

    [Fact]
    public async Task Other_devices_are_signed_out_and_this_one_stays_signed_in()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var otherDevice = (await client.LoginAsync(Email, ApiFactory.Password, rememberMe: true)).RefreshCookie();
        var thisLogin = await client.LoginAsync(Email, ApiFactory.Password, rememberMe: true);
        var token = (await thisLogin.JsonAsync()).GetProperty("accessToken").GetString()!;

        var changed = await ChangeAsync(client, token,
            new { currentPassword = ApiFactory.Password, newPassword = NewPassword, confirmPassword = NewPassword }, thisLogin.RefreshCookie());

        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostWithCookieAsync("/api/v1/auth/refresh", otherDevice)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostWithCookieAsync("/api/v1/auth/refresh", thisLogin.RefreshCookie())).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostWithCookieAsync("/api/v1/auth/refresh", changed.RefreshCookie())).StatusCode);
    }
}
