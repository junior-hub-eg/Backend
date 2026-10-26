using System.Net;
using System.Text.Json;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>Student Management (26 Oct 2026): the list carries email, level and join date, and the admin can add a student.</summary>
public sealed class AdminStudentsApiTests
{
    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }

    [Fact]
    public async Task The_list_has_email_level_and_join_date()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var students = (await OkAsync(await client.GetAsync("/api/v1/admin/students", admin))).EnumerateArray().ToList();

        Assert.All(students, s =>
        {
            Assert.Contains("@", s.GetProperty("email").GetString());
            Assert.Equal(JsonValueKind.String, s.GetProperty("joinedUtc").ValueKind);
        });
        var withTrack = students.First(s => s.GetProperty("trackCode").ValueKind == JsonValueKind.String);
        Assert.Contains(withTrack.GetProperty("level").GetString(), new[] { "Beginner", "Intermediate", "Advanced" });
        var inSquad = students.First(s => s.GetProperty("squadName").ValueKind == JsonValueKind.String);
        Assert.Equal(JsonValueKind.String, inSquad.GetProperty("squadId").ValueKind);
    }

    [Fact]
    public async Task The_admin_adds_a_student_who_can_sign_in_at_once()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        const string password = "Strong-Pass-123!";

        var added = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/students", admin,
            new { fullName = "Nour Added", email = "nour.added@example.com", password, gender = "Female" }));
        Assert.Equal("Nour Added", added.GetProperty("fullName").GetString());
        Assert.Equal("nour.added@example.com", added.GetProperty("email").GetString());

        var token = await client.LoginForTokenAsync("nour.added@example.com", password);
        Assert.False(string.IsNullOrEmpty(token));

        var again = await SendAsync(client, HttpMethod.Post, "/api/v1/admin/students", admin,
            new { fullName = "Copy", email = "nour.added@example.com", password, gender = "Female" });
        Assert.Equal("EMAIL_TAKEN", (await again.JsonAsync()).GetProperty("code").GetString());
        var invalid = await SendAsync(client, HttpMethod.Post, "/api/v1/admin/students", admin, new { fullName = "", email = "x", password = "1" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var student = await client.LoginForTokenAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Post, "/api/v1/admin/students", student,
            new { fullName = "X", email = "x@example.com", password, gender = "Male" })).StatusCode);
    }
}
