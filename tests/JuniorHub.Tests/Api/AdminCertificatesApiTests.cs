using System.Net;
using System.Text.Json;
using JuniorHub.Domain.Learning;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Tests.Api;

/// <summary>
/// Track completion and capstone certificates the admin manages (26 Oct 2026): the scan finds eligible students, the admin
/// approves, issues by hand or revokes, and anyone verifies a credential id on the public verify endpoint.
/// </summary>
public sealed class AdminCertificatesApiTests
{
    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }

    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await response.JsonAsync()).GetProperty("code").GetString());
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string path, string token, object? body = null) =>
        TracksApiTests.SendAsync(client, HttpMethod.Post, path, token, body ?? new { });

    private static async Task<Guid> DemoStudentIdAsync(ApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        return await db.Users.Where(u => u.Email == ApiFactory.DemoEmail).Select(u => u.Id).SingleAsync();
    }

    /// <summary>Marks every lesson of the track done for the student, as if they passed every quiz.</summary>
    private static async Task CompleteTrackAsync(ApiFactory factory, Guid studentId, string trackCode)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var lessons = await db.Lessons.Where(l => l.Module.Track.Code == trackCode).Select(l => l.Id).ToListAsync();
        Assert.NotEmpty(lessons);
        var progress = await db.LessonProgress.Where(p => p.StudentId == studentId && lessons.Contains(p.LessonId)).ToListAsync();
        foreach (var lessonId in lessons)
        {
            var row = progress.FirstOrDefault(p => p.LessonId == lessonId);
            if (row is null)
            {
                row = new LessonProgress(studentId, lessonId, hasSchoolLink: false, DateTime.UtcNow.AddDays(-3));
                db.LessonProgress.Add(row);
            }
            row.RecordQuizAttempt(true, DateTime.UtcNow.AddDays(-1));
        }
        await db.SaveChangesAsync();
    }

    private static JsonElement Find(JsonElement page, Guid studentId, string kind) =>
        page.GetProperty("items").EnumerateArray()
            .Single(c => c.GetProperty("studentId").GetGuid() == studentId && c.GetProperty("kind").GetString() == kind);

    [Fact]
    public async Task The_scan_adds_a_pending_certificate_for_eligible_students_once()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var studentId = await DemoStudentIdAsync(factory);
        await CompleteTrackAsync(factory, studentId, "TESTING");

        var first = await OkAsync(await PostAsync(client, "/api/v1/admin/certificates/scan", admin));
        Assert.True(first.GetProperty("added").GetInt32() >= 1);

        var pending = await OkAsync(await client.GetAsync("/api/v1/admin/certificates?status=Pending&kind=TrackCompletion&pageSize=100", admin));
        var mine = Find(pending, studentId, "TrackCompletion");
        Assert.Equal("Pending", mine.GetProperty("status").GetString());
        Assert.Equal("TESTING", mine.GetProperty("trackCode").GetString());
        Assert.Matches("^JH-CRT-[A-Z0-9]{6}$", mine.GetProperty("credentialId").GetString());
        Assert.Equal(100m, mine.GetProperty("score").GetDecimal());
        Assert.Equal(JsonValueKind.Null, mine.GetProperty("issuedUtc").ValueKind);

        // The demo's completed squad projects make capstone certificates too.
        var all = await OkAsync(await client.GetAsync("/api/v1/admin/certificates?pageSize=100", admin));
        Assert.Contains(all.GetProperty("items").EnumerateArray(), c => c.GetProperty("kind").GetString() == "Capstone");
        Assert.Equal(first.GetProperty("added").GetInt32(), all.GetProperty("counts").GetProperty("pending").GetInt32());

        // Running it again adds nothing.
        var second = await OkAsync(await PostAsync(client, "/api/v1/admin/certificates/scan", admin));
        Assert.Equal(0, second.GetProperty("added").GetInt32());
        var again = await OkAsync(await client.GetAsync("/api/v1/admin/certificates?pageSize=100", admin));
        Assert.Equal(all.GetProperty("total").GetInt32(), again.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Approving_issues_the_certificate_and_anyone_can_verify_it()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var studentId = await DemoStudentIdAsync(factory);
        await CompleteTrackAsync(factory, studentId, "TESTING");
        await OkAsync(await PostAsync(client, "/api/v1/admin/certificates/scan", admin));
        var pending = Find(await OkAsync(await client.GetAsync("/api/v1/admin/certificates?status=Pending&trackCode=testing&pageSize=100", admin)),
            studentId, "TrackCompletion");
        var id = pending.GetProperty("id").GetGuid();
        var code = pending.GetProperty("credentialId").GetString()!;

        // Pending: not public yet.
        await AssertErrorAsync(await client.GetAsync($"/api/v1/recruitment/certificates/{code}"), HttpStatusCode.NotFound, "CERTIFICATE_NOT_FOUND");

        var issued = await OkAsync(await PostAsync(client, $"/api/v1/admin/certificates/{id}/approve", admin));
        Assert.Equal("Issued", issued.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, issued.GetProperty("issuedUtc").ValueKind);
        Assert.Equal("Hub Admin", issued.GetProperty("signerName").GetString());
        Assert.Equal("Junior Hub Admin", issued.GetProperty("signerTitle").GetString());
        await AssertErrorAsync(await PostAsync(client, $"/api/v1/admin/certificates/{id}/approve", admin), HttpStatusCode.Conflict, "CERTIFICATE_NOT_PENDING");

        var verified = await OkAsync(await client.GetAsync($"/api/v1/recruitment/certificates/{code.ToLowerInvariant()}"));
        Assert.Equal(code, verified.GetProperty("code").GetString());
        Assert.Equal("Issued", verified.GetProperty("status").GetString());
        Assert.Equal("TrackCompletion", verified.GetProperty("kind").GetString());
        Assert.False(verified.GetProperty("isSimulation").GetBoolean());
        Assert.Equal("Hub Admin", verified.GetProperty("signerName").GetString());

        // The student sees it with their certificates and got a notification.
        var student = await client.LoginWithTrackAsync();
        var mine = await OkAsync(await client.GetAsync("/api/v1/student/certificates", student));
        Assert.Contains(mine.EnumerateArray(), c => c.GetProperty("code").GetString() == code);
        var notifications = await OkAsync(await client.GetAsync("/api/v1/notifications", student));
        Assert.Contains(notifications.EnumerateArray(), n => n.GetProperty("type").GetString() == "CertificateIssued");
    }

    [Fact]
    public async Task A_revoked_certificate_shows_as_revoked_when_verified()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var studentId = await DemoStudentIdAsync(factory);

        var issued = await OkAsync(await PostAsync(client, "/api/v1/admin/certificates", admin,
            new { studentId, trackCode = "TESTING", kind = "TrackCompletion" }));
        var id = issued.GetProperty("id").GetGuid();
        var code = issued.GetProperty("credentialId").GetString()!;

        await AssertErrorAsync(await PostAsync(client, $"/api/v1/admin/certificates/{id}/revoke", admin, new { reason = " " }),
            HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        var revoked = await OkAsync(await PostAsync(client, $"/api/v1/admin/certificates/{id}/revoke", admin, new { reason = "Issued by mistake" }));
        Assert.Equal("Revoked", revoked.GetProperty("status").GetString());
        Assert.Equal("Issued by mistake", revoked.GetProperty("revokeReason").GetString());
        await AssertErrorAsync(await PostAsync(client, $"/api/v1/admin/certificates/{id}/revoke", admin, new { reason = "Again" }),
            HttpStatusCode.Conflict, "CERTIFICATE_ALREADY_REVOKED");

        var verified = await OkAsync(await client.GetAsync($"/api/v1/recruitment/certificates/{code}"));
        Assert.Equal("Revoked", verified.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, verified.GetProperty("revokedUtc").ValueKind);

        // No longer on the student's list.
        var student = await client.LoginWithTrackAsync();
        var mine = await OkAsync(await client.GetAsync("/api/v1/student/certificates", student));
        Assert.DoesNotContain(mine.EnumerateArray(), c => c.GetProperty("code").GetString() == code);
    }

    [Fact]
    public async Task The_admin_issues_a_certificate_by_hand()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var studentId = await DemoStudentIdAsync(factory);

        var issued = await OkAsync(await PostAsync(client, "/api/v1/admin/certificates", admin,
            new { studentId, trackCode = "testing", kind = "Capstone", title = "Outstanding QA Capstone" }));
        Assert.Equal("Issued", issued.GetProperty("status").GetString());
        Assert.Equal("Capstone", issued.GetProperty("kind").GetString());
        Assert.Equal("Outstanding QA Capstone", issued.GetProperty("title").GetString());
        Assert.Equal("TESTING", issued.GetProperty("trackCode").GetString());
        Assert.Equal(studentId, issued.GetProperty("studentId").GetGuid());

        var detail = await OkAsync(await client.GetAsync($"/api/v1/admin/certificates/{issued.GetProperty("id").GetGuid()}", admin));
        Assert.Equal(issued.GetProperty("credentialId").GetString(), detail.GetProperty("credentialId").GetString());

        // The default title, then the checks.
        var completion = await OkAsync(await PostAsync(client, "/api/v1/admin/certificates", admin, new { studentId, trackCode = "TESTING" }));
        Assert.Equal("TrackCompletion", completion.GetProperty("kind").GetString());
        Assert.EndsWith("Track Completion", completion.GetProperty("title").GetString());
        await AssertErrorAsync(await PostAsync(client, "/api/v1/admin/certificates", admin, new { studentId, trackCode = "TESTING" }),
            HttpStatusCode.Conflict, "CERTIFICATE_EXISTS");
        await AssertErrorAsync(await PostAsync(client, "/api/v1/admin/certificates", admin, new { studentId, trackCode = "NOPE" }),
            HttpStatusCode.NotFound, "TRACK_NOT_FOUND");
        await AssertErrorAsync(await PostAsync(client, "/api/v1/admin/certificates", admin, new { studentId = Guid.NewGuid(), trackCode = "TESTING" }),
            HttpStatusCode.NotFound, "STUDENT_NOT_FOUND");
        await AssertErrorAsync(await PostAsync(client, "/api/v1/admin/certificates", admin, new { studentId, trackCode = "TESTING", kind = "Diploma" }),
            HttpStatusCode.BadRequest, "VALIDATION_FAILED");

        var search = await OkAsync(await client.GetAsync("/api/v1/admin/certificates?q=outstanding", admin));
        Assert.Equal(1, search.GetProperty("total").GetInt32());
        await AssertErrorAsync(await client.GetAsync("/api/v1/admin/certificates?status=Lost", admin), HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task The_stats_count_certificates_by_status_and_track()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var studentId = await DemoStudentIdAsync(factory);

        var empty = await OkAsync(await client.GetAsync("/api/v1/admin/certificates/stats", admin));
        Assert.Equal(0, empty.GetProperty("issued").GetInt32());

        await OkAsync(await PostAsync(client, "/api/v1/admin/certificates", admin, new { studentId, trackCode = "TESTING" }));
        var revoke = await OkAsync(await PostAsync(client, "/api/v1/admin/certificates", admin, new { studentId, trackCode = "TESTING", kind = "Capstone" }));
        await OkAsync(await PostAsync(client, $"/api/v1/admin/certificates/{revoke.GetProperty("id").GetGuid()}/revoke", admin, new { reason = "Duplicate" }));
        var added = (await OkAsync(await PostAsync(client, "/api/v1/admin/certificates/scan", admin))).GetProperty("added").GetInt32();

        var stats = await OkAsync(await client.GetAsync("/api/v1/admin/certificates/stats", admin));
        Assert.Equal(1, stats.GetProperty("issued").GetInt32());
        Assert.Equal(1, stats.GetProperty("revoked").GetInt32());
        Assert.Equal(added, stats.GetProperty("pending").GetInt32());
        Assert.Equal(1, stats.GetProperty("issuedThisMonth").GetInt32());
        var testing = stats.GetProperty("byTrack").EnumerateArray().Single(t => t.GetProperty("trackCode").GetString() == "TESTING");
        Assert.Equal(1, testing.GetProperty("issued").GetInt32());
        Assert.Equal(1, testing.GetProperty("revoked").GetInt32());
    }

    [Fact]
    public async Task Only_the_admin_manages_certificates()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/admin/certificates", student)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/admin/certificates/stats", student)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(client, "/api/v1/admin/certificates/scan", student)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/admin/certificates")).StatusCode);

        // A simulation certificate code still verifies as before.
        await AssertErrorAsync(await client.GetAsync("/api/v1/recruitment/certificates/JH-SIM-ZZZZZZ"), HttpStatusCode.NotFound, "CERTIFICATE_NOT_FOUND");
    }
}
