using System.Net;
using System.Text.Json;
using JuniorHub.Infrastructure.Seeding;

namespace JuniorHub.Tests.Api;

/// <summary>School activation, self sign-up and forgot password, against the seeded API.</summary>
public sealed class AccountApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string NewPassword = "New-pass-2026!";
    private readonly HttpClient _client = factory.CreateApiClient();

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await response.JsonAsync()).GetProperty("code").GetString());
    }

    // School activation ------------------------------------------------------------------------------

    [Fact]
    public async Task An_activation_code_shows_the_details_the_school_registered()
    {
        // Typed by hand: lower case and a space are fine.
        var response = await _client.PostJsonAsync("/api/v1/auth/activation/check", new { code = "k7m 4qz" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.JsonAsync();
        Assert.Equal("Salma Fathy", body.GetProperty("fullName").GetString());
        Assert.Equal("salma.fathy@juniorhub.demo", body.GetProperty("email").GetString());
        Assert.Equal("Ahmed Maher School", body.GetProperty("school").GetString());
        Assert.Equal(9, body.GetProperty("grade").GetInt32());
        Assert.Equal("9B", body.GetProperty("className").GetString());
    }

    [Fact]
    public async Task An_activation_link_works_like_the_code()
    {
        var link = $"https://juniorhub.com/activate/{DemoSeedBuilder.ActivationLinkToken("adam.nasser@juniorhub.demo")}";

        var response = await _client.PostJsonAsync("/api/v1/auth/activation/check", new { link });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Adam Nasser", (await response.JsonAsync()).GetProperty("fullName").GetString());
    }

    [Fact]
    public async Task A_wrong_code_gets_the_not_valid_message()
    {
        var response = await _client.PostJsonAsync("/api/v1/auth/activation/check", new { code = "ZZZZZZ" });

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "ACTIVATION_INVALID");
    }

    [Fact]
    public async Task A_student_not_activated_yet_cannot_sign_in()
    {
        var response = await _client.LoginAsync("adam.nasser@juniorhub.demo", ApiFactory.Password);

        await AssertProblemAsync(response, HttpStatusCode.Unauthorized, "INVALID_CREDENTIALS");
    }

    [Fact]
    public async Task The_new_password_must_follow_the_rules_and_match()
    {
        var weak = await _client.PostJsonAsync("/api/v1/auth/activation/complete",
            new { code = "P5H3NB", password = "short", confirmPassword = "short", gender = "Female" });
        var mismatch = await _client.PostJsonAsync("/api/v1/auth/activation/complete",
            new { code = "P5H3NB", password = NewPassword, confirmPassword = "Other-pass-1!", gender = "Female" });

        await AssertProblemAsync(weak, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True((await weak.JsonAsync()).GetProperty("errors").TryGetProperty("password", out _));
        Assert.True((await mismatch.JsonAsync()).GetProperty("errors").TryGetProperty("confirmPassword", out _));
    }

    [Fact]
    public async Task Activating_lets_the_student_sign_in_and_the_code_works_only_once()
    {
        var complete = await _client.PostJsonAsync("/api/v1/auth/activation/complete",
            new { code = "P5H3NB", password = NewPassword, confirmPassword = NewPassword, gender = "Female" });

        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);
        Assert.Equal("jana.samy@juniorhub.demo", (await complete.JsonAsync()).GetProperty("email").GetString());

        var login = await _client.LoginAsync("jana.samy@juniorhub.demo", NewPassword);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal("9B", (await login.JsonAsync()).GetProperty("student").GetProperty("className").GetString());

        await AssertProblemAsync(await _client.PostJsonAsync("/api/v1/auth/activation/check", new { code = "P5H3NB" }),
            HttpStatusCode.Conflict, "ACTIVATION_USED");
    }

    // Self sign-up -----------------------------------------------------------------------------------

    private Task<HttpResponseMessage> RegisterAsync(string email, string password = NewPassword) =>
        _client.PostJsonAsync("/api/v1/auth/register", new { fullName = "Hassan Omar", phone = "01012345678", email, password, gender = "Male" });

    [Fact]
    public async Task Sign_up_then_confirm_the_email_code_then_sign_in_as_an_independent_student()
    {
        const string email = "hassan.omar@example.com";

        var register = await RegisterAsync(email);
        Assert.Equal(HttpStatusCode.Accepted, register.StatusCode);
        Assert.Equal(email, (await register.JsonAsync()).GetProperty("email").GetString());

        // Not active until the email is confirmed.
        await AssertProblemAsync(await _client.LoginAsync(email, NewPassword), HttpStatusCode.Forbidden, "EMAIL_NOT_CONFIRMED");
        await AssertProblemAsync(await _client.PostJsonAsync("/api/v1/auth/register/confirm", new { email, code = "000000" }),
            HttpStatusCode.BadRequest, "CODE_INVALID");

        var confirm = await _client.PostJsonAsync("/api/v1/auth/register/confirm", new { email, code = ApiFactory.DemoCode });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);

        var login = await _client.LoginAsync(email, NewPassword);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var student = (await login.JsonAsync()).GetProperty("student");
        Assert.Equal("Hassan", student.GetProperty("firstName").GetString());
        Assert.Equal(JsonValueKind.Null, student.GetProperty("grade").ValueKind);

        // An independent student: no school, no squad, no school-lesson card.
        var token = await _client.LoginForTokenAsync(email, NewPassword);
        var me = await (await _client.GetAsync("/api/v1/me", token)).JsonAsync();
        Assert.Equal(JsonValueKind.Null, me.GetProperty("school").ValueKind);
        var hub = await (await _client.GetAsync("/api/v1/hub", token)).JsonAsync();
        Assert.Equal(JsonValueKind.Null, hub.GetProperty("interns").GetProperty("squad").ValueKind);
        Assert.False(hub.GetProperty("courses").GetProperty("hasTrack").GetBoolean());
    }

    [Fact]
    public async Task An_email_that_already_has_an_account_cannot_sign_up_again()
    {
        await AssertProblemAsync(await RegisterAsync(ApiFactory.DemoEmail), HttpStatusCode.Conflict, "EMAIL_TAKEN");
    }

    [Fact]
    public async Task Sign_up_needs_the_strong_password_rule()
    {
        var response = await RegisterAsync("weak.password@example.com", "abc123");

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty("password", out _));
    }

    [Fact]
    public async Task A_new_code_cannot_be_sent_straight_away()
    {
        const string email = "resend.test@example.com";
        Assert.Equal(HttpStatusCode.Accepted, (await RegisterAsync(email)).StatusCode);

        var resend = await _client.PostJsonAsync("/api/v1/auth/codes/resend", new { email, flow = "Signup" });

        await AssertProblemAsync(resend, HttpStatusCode.TooManyRequests, "CODE_RESEND_TOO_SOON");
    }

    [Fact]
    public async Task Five_wrong_codes_use_the_code_up()
    {
        const string email = "many.tries@example.com";
        await RegisterAsync(email);

        for (var i = 0; i < 4; i++)
            await AssertProblemAsync(await _client.PostJsonAsync("/api/v1/auth/register/confirm", new { email, code = "999999" }),
                HttpStatusCode.BadRequest, "CODE_INVALID");
        await AssertProblemAsync(await _client.PostJsonAsync("/api/v1/auth/register/confirm", new { email, code = "999999" }),
            HttpStatusCode.BadRequest, "CODE_TOO_MANY_ATTEMPTS");

        // Even the right code no longer works.
        await AssertProblemAsync(await _client.PostJsonAsync("/api/v1/auth/register/confirm", new { email, code = ApiFactory.DemoCode }),
            HttpStatusCode.BadRequest, "CODE_TOO_MANY_ATTEMPTS");
    }

    // Forgot password --------------------------------------------------------------------------------

    [Fact]
    public async Task Forgot_password_answers_the_same_for_unknown_emails()
    {
        var unknown = await _client.PostJsonAsync("/api/v1/auth/password/forgot", new { email = "nobody@example.com" });
        var known = await _client.PostJsonAsync("/api/v1/auth/password/forgot", new { email = "hamza.ayman@juniorhub.demo" });

        Assert.Equal(HttpStatusCode.Accepted, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
        Assert.Equal((await unknown.JsonAsync()).EnumerateObject().Select(p => p.Name), (await known.JsonAsync()).EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public async Task Reset_the_password_with_the_email_code()
    {
        const string email = "karim.ashraf@juniorhub.demo";
        Assert.Equal(HttpStatusCode.Accepted, (await _client.PostJsonAsync("/api/v1/auth/password/forgot", new { email })).StatusCode);

        await AssertProblemAsync(await _client.PostJsonAsync("/api/v1/auth/password/verify-code", new { email, code = "111111" }),
            HttpStatusCode.BadRequest, "CODE_INVALID");

        var verify = await _client.PostJsonAsync("/api/v1/auth/password/verify-code", new { email, code = ApiFactory.DemoCode });
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        var resetToken = (await verify.JsonAsync()).GetProperty("resetToken").GetString();

        var reset = await _client.PostJsonAsync("/api/v1/auth/password/reset",
            new { resetToken, password = NewPassword, confirmPassword = NewPassword });
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);

        await AssertProblemAsync(await _client.LoginAsync(email, ApiFactory.Password), HttpStatusCode.Unauthorized, "INVALID_CREDENTIALS");
        Assert.Equal(HttpStatusCode.OK, (await _client.LoginAsync(email, NewPassword)).StatusCode);

        // The ticket works once.
        await AssertProblemAsync(await _client.PostJsonAsync("/api/v1/auth/password/reset",
            new { resetToken, password = "Another-pass-3!", confirmPassword = "Another-pass-3!" }), HttpStatusCode.BadRequest, "RESET_EXPIRED");
    }

    [Fact]
    public async Task A_password_reset_signs_out_remembered_sessions()
    {
        const string email = "laila.hesham@juniorhub.demo";
        var cookie = (await _client.LoginAsync(email, ApiFactory.Password, rememberMe: true)).RefreshCookie();

        await _client.PostJsonAsync("/api/v1/auth/password/forgot", new { email });
        var verify = await _client.PostJsonAsync("/api/v1/auth/password/verify-code", new { email, code = ApiFactory.DemoCode });
        var resetToken = (await verify.JsonAsync()).GetProperty("resetToken").GetString();
        await _client.PostJsonAsync("/api/v1/auth/password/reset", new { resetToken, password = NewPassword, confirmPassword = NewPassword });

        await AssertProblemAsync(await _client.PostWithCookieAsync("/api/v1/auth/refresh", cookie), HttpStatusCode.Unauthorized, "SESSION_EXPIRED");
    }
}

public sealed class RateLimitApiTests(LowRateLimitApiFactory factory) : IClassFixture<LowRateLimitApiFactory>
{
    [Fact]
    public async Task Too_many_auth_requests_from_one_place_are_refused_for_a_minute()
    {
        var client = factory.CreateApiClient();
        for (var i = 0; i < 3; i++) await client.LoginAsync("nobody@example.com", "wrong");

        var refused = await client.LoginAsync("nobody@example.com", "wrong");

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal("TOO_MANY_REQUESTS", (await refused.JsonAsync()).GetProperty("code").GetString());
    }
}

public sealed class SessionRefreshLimitApiTests(LowRateLimitApiFactory factory) : IClassFixture<LowRateLimitApiFactory>
{
    [Fact]
    public async Task Signed_in_students_of_one_school_keep_refreshing_after_the_sign_in_limit_is_reached()
    {
        var client = factory.CreateApiClient();
        var cookie = (await client.LoginAsync(ApiFactory.DemoEmail, ApiFactory.Password, rememberMe: true)).RefreshCookie();
        for (var i = 0; i < 2; i++) await client.LoginAsync("nobody@example.com", "wrong");
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.LoginAsync("nobody@example.com", "wrong")).StatusCode);

        // Same IP, limit reached: the session still renews, the sign-up page still loads, and logging out still works.
        for (var i = 0; i < 5; i++)
        {
            var refreshed = await client.PostWithCookieAsync("/api/v1/auth/refresh", cookie);
            Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
            cookie = refreshed.RefreshCookie() ?? cookie;
        }
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/auth/signup-options")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostWithCookieAsync("/api/v1/auth/logout", cookie)).StatusCode);
    }
}
