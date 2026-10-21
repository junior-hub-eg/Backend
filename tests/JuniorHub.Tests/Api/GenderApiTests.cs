using System.Net;
using System.Text.Json;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>Boy or girl: asked at sign-up and activation (or once later), and it decides which avatars a student can pick.</summary>
public sealed class GenderApiTests
{
    private const string NewPassword = "New-pass-2026!";

    private static async Task<JsonElement> MeAsync(HttpClient client, string token) =>
        await (await client.GetAsync("/api/v1/me", token)).JsonAsync();

    /// <summary>Makes a demo student one from before the gender question: no gender and no avatar.</summary>
    private static async Task ForgetGenderAsync(ApiFactory api, string email = ApiFactory.DemoEmail)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var student = await db.Students.SingleAsync(s => s.User.Email == email);
        db.Entry(student).Property(s => s.Gender).CurrentValue = null;
        student.PhotoUrl = null;
        await db.SaveChangesAsync();
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await response.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Sign_up_needs_a_gender()
    {
        await using var api = new ApiFactory();
        var client = api.CreateApiClient();

        var response = await client.PostJsonAsync("/api/v1/auth/register",
            new { fullName = "Hassan Omar", phone = "01012345678", email = "hassan@example.com", password = NewPassword });

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty("gender", out _));
    }

    [Fact]
    public async Task A_girl_who_signs_up_starts_with_a_girl_avatar()
    {
        await using var api = new ApiFactory();
        var client = api.CreateApiClient();
        const string email = "mariam@example.com";

        await client.PostJsonAsync("/api/v1/auth/register",
            new { fullName = "Mariam Adel", phone = "01012345678", email, password = NewPassword, gender = "Female" });
        await client.PostJsonAsync("/api/v1/auth/register/confirm", new { email, code = ApiFactory.DemoCode });

        var me = await MeAsync(client, await client.LoginForTokenAsync(email, NewPassword));
        Assert.Equal("Female", me.GetProperty("gender").GetString());
        Assert.Equal("/images/avatars/girl-1-smile.webp", me.GetProperty("photoUrl").GetString());
    }

    [Fact]
    public async Task Activation_needs_a_gender_and_saves_it()
    {
        await using var api = new ApiFactory();
        var client = api.CreateApiClient();

        var missing = await client.PostJsonAsync("/api/v1/auth/activation/complete",
            new { code = "P5H3NB", password = NewPassword, confirmPassword = NewPassword });
        await AssertProblemAsync(missing, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True((await missing.JsonAsync()).GetProperty("errors").TryGetProperty("gender", out _));

        var complete = await client.PostJsonAsync("/api/v1/auth/activation/complete",
            new { code = "P5H3NB", password = NewPassword, confirmPassword = NewPassword, gender = "Female" });
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);

        var me = await MeAsync(client, await client.LoginForTokenAsync("jana.samy@juniorhub.demo", NewPassword));
        Assert.Equal("Female", me.GetProperty("gender").GetString());
        Assert.Equal("/images/avatars/girl-1-smile.webp", me.GetProperty("photoUrl").GetString());
    }

    [Fact]
    public async Task A_student_from_before_chooses_a_gender_once()
    {
        await using var api = new ApiFactory();
        var client = api.CreateApiClient();
        await ForgetGenderAsync(api);
        var token = await client.LoginForTokenAsync();
        Assert.Equal(JsonValueKind.Null, (await MeAsync(client, token)).GetProperty("gender").ValueKind);

        var set = await SendAsync(client, HttpMethod.Put, "/api/v1/me/gender", token, new { gender = "Male" });

        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        Assert.Equal("Male", (await set.JsonAsync()).GetProperty("gender").GetString());
        await AssertProblemAsync(await SendAsync(client, HttpMethod.Put, "/api/v1/me/gender", token, new { gender = "Female" }),
            HttpStatusCode.Conflict, "GENDER_ALREADY_SET");
    }

    [Fact]
    public async Task An_unknown_gender_is_refused()
    {
        await using var api = new ApiFactory();
        var client = api.CreateApiClient();

        var response = await SendAsync(client, HttpMethod.Put, "/api/v1/me/gender", await client.LoginForTokenAsync(), new { gender = "Robot" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Choosing_a_gender_keeps_a_matching_avatar_and_replaces_one_of_the_other_gender()
    {
        await using var api = new ApiFactory();
        var client = api.CreateApiClient();
        await ForgetGenderAsync(api);
        await ForgetGenderAsync(api, "omar.khaled@juniorhub.demo");
        var token = await client.LoginForTokenAsync();
        await SendAsync(client, HttpMethod.Put, "/api/v1/me/avatar", token, new { avatar = "girl-1-strong" });

        var boy = await (await SendAsync(client, HttpMethod.Put, "/api/v1/me/gender", token, new { gender = "Male" })).JsonAsync();
        Assert.Equal("/images/avatars/boy-1-smile.webp", boy.GetProperty("photoUrl").GetString());

        var other = api.CreateApiClient();
        var otherToken = await other.LoginForTokenAsync("omar.khaled@juniorhub.demo");
        await SendAsync(other, HttpMethod.Put, "/api/v1/me/avatar", otherToken, new { avatar = "boy-3-reading" });
        var kept = await (await SendAsync(other, HttpMethod.Put, "/api/v1/me/gender", otherToken, new { gender = "Male" })).JsonAsync();
        Assert.Equal("/images/avatars/boy-3-reading.webp", kept.GetProperty("photoUrl").GetString());
    }

    [Fact]
    public async Task A_boy_picks_only_boy_avatars()
    {
        await using var api = new ApiFactory();
        var client = api.CreateApiClient();
        await ForgetGenderAsync(api);
        var token = await client.LoginForTokenAsync();
        await SendAsync(client, HttpMethod.Put, "/api/v1/me/gender", token, new { gender = "Male" });

        await AssertProblemAsync(await SendAsync(client, HttpMethod.Put, "/api/v1/me/avatar", token, new { avatar = "girl-2-happy" }),
            HttpStatusCode.BadRequest, "AVATAR_WRONG_GENDER");
        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(client, HttpMethod.Put, "/api/v1/me/avatar", token, new { avatar = "boy-4-happy" })).StatusCode);
    }
}
