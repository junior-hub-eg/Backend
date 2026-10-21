using System.Net;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>A student who signed up alone (no school, grade or class) opens every part of the profile page.</summary>
public sealed class SignedUpStudentProfileTests
{
    [Fact]
    public async Task Every_part_of_the_profile_page_answers()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        const string email = "self.signed.up@example.com";
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostJsonAsync("/api/v1/auth/register",
            new { fullName = "Nada Sami", phone = "01012345678", email, password = "Strong-pass-1!", gender = "Female" })).StatusCode);
        (await client.PostJsonAsync("/api/v1/auth/register/confirm", new { email, code = ApiFactory.DemoCode })).EnsureSuccessStatusCode();
        var token = await client.LoginForTokenAsync(email, "Strong-pass-1!");

        // Like the student in the screenshot: a track from the placement test.
        var test = await (await client.GetAsync("/api/v1/tracks/frontend/placement", token)).JsonAsync();
        (await SendAsync(client, HttpMethod.Post, "/api/v1/tracks/frontend/placement", token,
            new { answers = test.GetProperty("questions").EnumerateArray().Select(_ => 0) })).EnsureSuccessStatusCode();

        foreach (var path in new[] { "/api/v1/me", "/api/v1/hub", "/api/v1/tracks", "/api/v1/student/mentor", "/api/v1/student/achievements", "/api/v1/student/certificates" })
        {
            var response = await client.GetAsync(path, token);
            Assert.True(response.IsSuccessStatusCode, $"{path} answered {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        }
    }
}
