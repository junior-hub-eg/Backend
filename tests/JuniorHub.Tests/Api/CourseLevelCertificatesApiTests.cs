using System.Net;
using System.Text.Json;
using JuniorHub.Domain.Tracks;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>
/// A certificate for each finished course level (26 Oct 2026): when a student finishes a level (its lessons and its
/// exam) a pending certificate waits for the admin, who signs it; the student then sees it on Certification.
/// </summary>
public sealed class CourseLevelCertificatesApiTests
{
    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }

    [Fact]
    public async Task Each_finished_course_level_gets_a_certificate_the_admin_signs()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginForTokenAsync();
        (await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", student, new { trackCode = "FRONTEND" })).EnsureSuccessStatusCode();

        await CoursesApiTests.FinishFirstCourseAsync(factory, client, student, "frontend");

        var admin = await client.AdminTokenAsync();
        var page = await OkAsync(await client.GetAsync("/api/v1/admin/certificates?kind=CourseLevel&status=Pending&pageSize=50", admin));
        var html = page.GetProperty("items").EnumerateArray().Where(c => c.GetProperty("courseTitle").GetString() == "HTML").ToList();
        Assert.Single(html.Select(c => c.GetProperty("studentId").GetGuid()).Distinct());
        Assert.Equal(["Beginner", "Intermediate", "Advanced"], html.Select(c => c.GetProperty("level").GetString()).OrderBy(Order));
        Assert.Contains(html, c => c.GetProperty("title").GetString() == "HTML · Beginner Level");
        // The score is the passed exam's: a pass needs 60%.
        Assert.All(html, c => Assert.InRange(c.GetProperty("score").GetDecimal(), 60m, 100m));

        // Scanning again adds nothing: one certificate per level.
        await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/certificates/scan", admin, new { }));
        var studentId = html[0].GetProperty("studentId").GetGuid();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            Assert.Equal(3, await db.TrackCertificates.CountAsync(c => c.StudentId == studentId && c.Kind == TrackCertificateKind.CourseLevel));
        }

        // Not on the student's page until the admin signs it.
        var before = await OkAsync(await client.GetAsync("/api/v1/student/certificates", student));
        Assert.DoesNotContain(before.EnumerateArray(), c => c.GetProperty("kind").GetString() == "CourseLevel");

        var beginner = html.Single(c => c.GetProperty("level").GetString() == "Beginner").GetProperty("id").GetGuid();
        var signed = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/certificates/{beginner}/approve", admin, new { }));
        Assert.Equal("Issued", signed.GetProperty("status").GetString());

        var mine = await OkAsync(await client.GetAsync("/api/v1/student/certificates", student));
        var cert = mine.EnumerateArray().Single(c => c.GetProperty("kind").GetString() == "CourseLevel");
        Assert.Equal("HTML · Beginner Level", cert.GetProperty("title").GetString());

        var notes = await OkAsync(await client.GetAsync("/api/v1/notifications", student));
        Assert.Contains(notes.EnumerateArray(), n => n.GetProperty("type").GetString() == "CertificateIssued");

        // The admin cannot issue one by hand: it comes from a finished level.
        var byHand = await SendAsync(client, HttpMethod.Post, "/api/v1/admin/certificates", admin,
            new { studentId = signed.GetProperty("studentId").GetGuid(), trackCode = "FRONTEND", kind = "CourseLevel" });
        Assert.Equal(HttpStatusCode.BadRequest, byHand.StatusCode);
    }

    private static int Order(string? level) => level switch { "Beginner" => 0, "Intermediate" => 1, _ => 2 };
}
