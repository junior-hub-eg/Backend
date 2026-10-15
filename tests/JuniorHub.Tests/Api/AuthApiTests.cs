using System.Net;
using System.Net.Http.Json;

namespace JuniorHub.Tests.Api;

public sealed class AuthApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateApiClient();

    [Fact]
    public async Task Correct_credentials_return_an_eight_hour_token_and_the_student()
    {
        var response = await _client.LoginAsync(" Mohammed.Yasser@JuniorHub.Demo ", ApiFactory.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.JsonAsync();
        Assert.False(string.IsNullOrEmpty(body.GetProperty("accessToken").GetString()));
        Assert.Equal(28800, body.GetProperty("expiresIn").GetInt32());
        Assert.Equal("Mohammed", body.GetProperty("student").GetProperty("firstName").GetString());
        Assert.Equal(9, body.GetProperty("student").GetProperty("grade").GetInt32());
        Assert.Equal("9A", body.GetProperty("student").GetProperty("className").GetString());
        Assert.Null(response.RefreshSetCookie());
    }

    [Fact]
    public async Task Remember_me_sets_a_secure_http_only_strict_refresh_cookie()
    {
        var response = await _client.LoginAsync(ApiFactory.DemoEmail, ApiFactory.Password, rememberMe: true);

        var cookie = response.RefreshSetCookie();
        Assert.NotNull(cookie);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/v1/auth", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Unknown_email_and_wrong_password_get_the_same_answer()
    {
        var unknown = await _client.LoginAsync("nobody@juniorhub.demo", ApiFactory.Password);
        var wrong = await _client.LoginAsync("nour.hassan@juniorhub.demo", "wrong-password");

        foreach (var response in new[] { unknown, wrong })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            var body = await response.JsonAsync();
            Assert.Equal("INVALID_CREDENTIALS", body.GetProperty("code").GetString());
            Assert.Equal("Email or password is incorrect.", body.GetProperty("title").GetString());
        }
    }

    [Fact]
    public async Task A_badly_formatted_email_is_a_validation_error_per_field()
    {
        var response = await _client.LoginAsync("not-an-email", "");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.JsonAsync();
        Assert.Equal("VALIDATION_FAILED", body.GetProperty("code").GetString());
        Assert.True(body.GetProperty("errors").TryGetProperty("email", out _));
        Assert.True(body.GetProperty("errors").TryGetProperty("password", out _));
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_for_five_minutes()
    {
        const string email = "youssef.adel@juniorhub.demo";
        for (var i = 0; i < 4; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await _client.LoginAsync(email, "wrong")).StatusCode);

        var fifth = await _client.LoginAsync(email, "wrong");
        Assert.Equal(HttpStatusCode.Locked, fifth.StatusCode);
        var body = await fifth.JsonAsync();
        Assert.Equal("ACCOUNT_LOCKED", body.GetProperty("code").GetString());
        Assert.Equal(5, body.GetProperty("minutesRemaining").GetInt32());

        // Even the right password is refused while locked.
        Assert.Equal(HttpStatusCode.Locked, (await _client.LoginAsync(email, ApiFactory.Password)).StatusCode);
    }

    [Fact]
    public async Task The_refresh_cookie_gives_a_new_token_once_and_is_replaced()
    {
        var login = await _client.LoginAsync("mariam.tarek@juniorhub.demo", ApiFactory.Password, rememberMe: true);
        var firstCookie = login.RefreshCookie();

        var refreshed = await _client.PostWithCookieAsync("/api/v1/auth/refresh", firstCookie);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        Assert.Equal("Mariam", (await refreshed.JsonAsync()).GetProperty("student").GetProperty("firstName").GetString());
        var secondCookie = refreshed.RefreshCookie();
        Assert.NotNull(secondCookie);
        Assert.NotEqual(firstCookie, secondCookie);

        // The first cookie was used up by the refresh.
        var reused = await _client.PostWithCookieAsync("/api/v1/auth/refresh", firstCookie);
        Assert.Equal(HttpStatusCode.Unauthorized, reused.StatusCode);
        Assert.Equal("SESSION_EXPIRED", (await reused.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_cookie()
    {
        var login = await _client.LoginAsync("ahmed.samir@juniorhub.demo", ApiFactory.Password, rememberMe: true);
        var cookie = login.RefreshCookie();

        var logout = await _client.PostWithCookieAsync("/api/v1/auth/logout", cookie);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Contains("expires=Thu, 01 Jan 1970", logout.RefreshSetCookie(), StringComparison.OrdinalIgnoreCase);

        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostWithCookieAsync("/api/v1/auth/refresh", cookie)).StatusCode);
    }

    [Fact]
    public async Task Refresh_without_a_cookie_asks_to_sign_in_again()
    {
        var response = await _client.PostAsync("/api/v1/auth/refresh", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Your session has ended. Please sign in again.", (await response.JsonAsync()).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Student_endpoints_need_a_valid_token()
    {
        var missing = await _client.GetAsync("/api/v1/me");
        var forged = await _client.GetAsync("/api/v1/me", "not-a-real-token");

        foreach (var response in new[] { missing, forged })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("UNAUTHENTICATED", (await response.JsonAsync()).GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task Me_returns_the_signed_in_student()
    {
        var token = await _client.LoginForTokenAsync();

        var response = await _client.GetAsync("/api/v1/me", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.JsonAsync();
        Assert.Equal("Mohammed Yasser", body.GetProperty("fullName").GetString());
        Assert.Equal(ApiFactory.DemoEmail, body.GetProperty("email").GetString());
        Assert.Equal("Ahmed Maher School", body.GetProperty("school").GetProperty("name").GetString());
        Assert.Equal(40, body.GetProperty("totalXp").GetInt32());
    }

    [Fact]
    public async Task Health_is_open_without_a_token()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/health")).StatusCode);
    }
}
