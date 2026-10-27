using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Tests.Api;

/// <summary>
/// The admin watches the teachers (27 Oct 2026): every teacher with their numbers, and each teacher's own pages, read only,
/// on the seeded teacher workspace.
/// </summary>
public sealed class AdminTeachersApiTests
{
    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }

    private static async Task<(ApiFactory Factory, HttpClient Client, string Admin)> SeededAsync()
    {
        var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        using (var fill = factory.Services.CreateScope())
            await new TeacherWorkspaceSeed(fill.ServiceProvider.GetRequiredService<JuniorHubDbContext>(), TimeProvider.System).FillAsync(CancellationToken.None);
        var admin = (await OkAsync(await client.PostAsJsonAsync("/api/v1/auth/admin/login",
            new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword }))).GetProperty("accessToken").GetString()!;
        return (factory, client, admin);
    }

    private static async Task<Guid> TeacherIdAsync(HttpClient client, string admin, string email) =>
        (await OkAsync(await client.GetAsync("/api/v1/admin/teachers", admin))).GetProperty("teachers").EnumerateArray()
            .Single(t => t.GetProperty("email").GetString() == email).GetProperty("id").GetGuid();

    [Fact]
    public async Task The_admin_sees_every_teacher_with_classes_students_grading_and_questions()
    {
        var (factory, client, admin) = await SeededAsync();
        await using var _ = factory;

        var page = await OkAsync(await client.GetAsync("/api/v1/admin/teachers", admin));
        var mona = page.GetProperty("teachers").EnumerateArray().Single(t => t.GetProperty("email").GetString() == TeacherWorkspaceSeed.ArabicTeacherEmail);
        Assert.Equal("Active", mona.GetProperty("status").GetString());
        Assert.Contains("Language", mona.GetProperty("subjects").EnumerateArray().Select(s => s.GetString()));
        Assert.True(mona.GetProperty("classes").GetInt32() > 0);
        Assert.True(mona.GetProperty("students").GetInt32() > 0);
        Assert.True(mona.GetProperty("assignments").GetInt32() > 0);
        Assert.True(page.GetProperty("stats").GetProperty("teachers").GetInt32() >= 2);

        // The teacher's own numbers match what the teacher sees.
        var token = await client.LoginForTokenAsync(TeacherWorkspaceSeed.ArabicTeacherEmail);
        var own = await OkAsync(await client.GetAsync("/api/v1/teacher/assignments", token));
        Assert.Equal(own.GetArrayLength(), mona.GetProperty("assignments").GetInt32());

        var one = await OkAsync(await client.GetAsync($"/api/v1/admin/teachers/{mona.GetProperty("id").GetGuid()}", admin));
        Assert.Equal(mona.GetProperty("students").GetInt32(), one.GetProperty("students").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/admin/teachers/{Guid.NewGuid()}", admin)).StatusCode);
    }

    [Fact]
    public async Task The_admin_opens_a_teachers_own_pages_as_the_teacher_sees_them()
    {
        var (factory, client, admin) = await SeededAsync();
        await using var _ = factory;
        var id = await TeacherIdAsync(client, admin, TeacherWorkspaceSeed.ArabicTeacherEmail);
        var token = await client.LoginForTokenAsync(TeacherWorkspaceSeed.ArabicTeacherEmail);

        foreach (var path in new[] { "dashboard", "students", "classes", "assignments", "questions?all=true", "messages", "calendar", "progress" })
        {
            var asAdmin = await (await client.GetAsync($"/api/v1/admin/teachers/{id}/{path}", admin)).Content.ReadAsStringAsync();
            var asTeacher = await (await client.GetAsync($"/api/v1/teacher/{path}", token)).Content.ReadAsStringAsync();
            Assert.Equal(asTeacher, asAdmin);
        }

        var classId = (await OkAsync(await client.GetAsync($"/api/v1/admin/teachers/{id}/classes", admin)))[0].GetProperty("id").GetGuid();
        await OkAsync(await client.GetAsync($"/api/v1/admin/teachers/{id}/classes/{classId}", admin));
        await OkAsync(await client.GetAsync($"/api/v1/admin/teachers/{id}/messages/classes/{classId}", admin));
        var assignmentId = (await OkAsync(await client.GetAsync($"/api/v1/admin/teachers/{id}/assignments", admin)))[0].GetProperty("id").GetGuid();
        await OkAsync(await client.GetAsync($"/api/v1/admin/teachers/{id}/assignments/{assignmentId}", admin));

        // Another teacher's class is not this teacher's.
        var nour = await TeacherIdAsync(client, admin, TeacherWorkspaceSeed.TeacherEmail);
        var nourAssignment = (await OkAsync(await client.GetAsync($"/api/v1/admin/teachers/{nour}/assignments", admin)))[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/admin/teachers/{id}/assignments/{nourAssignment}", admin)).StatusCode);
    }

    [Fact]
    public async Task Reading_a_conversation_as_the_admin_leaves_it_unread_for_the_teacher()
    {
        var (factory, client, admin) = await SeededAsync();
        await using var _ = factory;
        var id = await TeacherIdAsync(client, admin, TeacherWorkspaceSeed.ArabicTeacherEmail);

        var waiting = (await OkAsync(await client.GetAsync($"/api/v1/admin/teachers/{id}/messages", admin))).GetProperty("direct").EnumerateArray()
            .First(d => d.GetProperty("unread").GetInt32() > 0);
        var studentId = waiting.GetProperty("studentId").GetGuid();
        var thread = await OkAsync(await client.GetAsync($"/api/v1/admin/teachers/{id}/messages/students/{studentId}", admin));
        Assert.True(thread.GetProperty("messages").GetArrayLength() > 0);

        var token = await client.LoginForTokenAsync(TeacherWorkspaceSeed.ArabicTeacherEmail);
        var after = (await OkAsync(await client.GetAsync("/api/v1/teacher/messages", token))).GetProperty("direct").EnumerateArray()
            .Single(d => d.GetProperty("studentId").GetGuid() == studentId);
        Assert.Equal(waiting.GetProperty("unread").GetInt32(), after.GetProperty("unread").GetInt32());
    }

    [Fact]
    public async Task Only_admins_open_the_teacher_pages()
    {
        var (factory, client, admin) = await SeededAsync();
        await using var _ = factory;
        var id = await TeacherIdAsync(client, admin, TeacherWorkspaceSeed.ArabicTeacherEmail);
        var teacher = await client.LoginForTokenAsync(TeacherWorkspaceSeed.TeacherEmail);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/admin/teachers", teacher)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/v1/admin/teachers/{id}/messages", teacher)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/v1/admin/teachers/{id}/dashboard")).StatusCode);
    }

    // ---------- The admin manages the teacher accounts and their classes (27 Oct 2026) ----------

    private const string NewPassword = "Teacher-pass-1!";

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string token, object? body = null) =>
        TracksApiTests.SendAsync(client, method, path, token, body);

    private static async Task<JsonElement> AddTeacherAsync(HttpClient client, string admin, string email)
    {
        var schoolId = (await OkAsync(await client.GetAsync("/api/v1/auth/signup-options"))).GetProperty("schools")[0].GetProperty("id").GetGuid();
        return await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/teachers", admin, new
        {
            fullName = "Salma Fathy", email, password = NewPassword, schoolId, subjects = new[] { "Math" }, grades = new[] { 9 },
        }));
    }

    [Fact]
    public async Task The_admin_adds_a_teacher_who_signs_in_at_once_and_edits_them()
    {
        var (factory, client, admin) = await SeededAsync();
        await using var _ = factory;

        var added = await AddTeacherAsync(client, admin, "salma.teacher@example.com");
        Assert.Equal("Active", added.GetProperty("status").GetString());
        Assert.True(added.GetProperty("classes").GetInt32() > 0);
        var id = added.GetProperty("id").GetGuid();
        var token = await client.LoginForTokenAsync("salma.teacher@example.com", NewPassword);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/teacher/dashboard", token)).StatusCode);

        var again = await SendAsync(client, HttpMethod.Post, "/api/v1/admin/teachers", admin, new
        {
            fullName = "Other", email = "salma.teacher@example.com", password = NewPassword,
            schoolId = added.GetProperty("schoolId").GetGuid(), subjects = new[] { "Math" }, grades = new[] { 9 },
        });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        var invalid = await SendAsync(client, HttpMethod.Post, "/api/v1/admin/teachers", admin, new { fullName = "", email = "x", password = "1", subjects = Array.Empty<string>() });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var edited = await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/teachers/{id}", admin, new
        {
            fullName = "Salma Adel", schoolId = added.GetProperty("schoolId").GetGuid(), subjects = new[] { "Math", "Physics" }, grades = new[] { 9, 10 },
        }));
        Assert.Equal("Salma Adel", edited.GetProperty("fullName").GetString());
        Assert.Equal(["Math", "Physics"], edited.GetProperty("subjects").EnumerateArray().Select(s => s.GetString()!));
        Assert.Equal([9, 10], edited.GetProperty("grades").EnumerateArray().Select(g => g.GetInt32()));

        // A new password: the old one stops working.
        Assert.Equal(HttpStatusCode.NoContent,
            (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/teachers/{id}/password", admin, new { password = "Another-pass-2!" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.LoginAsync("salma.teacher@example.com", NewPassword)).StatusCode);
        await client.LoginForTokenAsync("salma.teacher@example.com", "Another-pass-2!");
    }

    [Fact]
    public async Task A_deactivated_teacher_cannot_sign_in_or_open_their_pages_until_activated_again()
    {
        var (factory, client, admin) = await SeededAsync();
        await using var _ = factory;
        var id = (await AddTeacherAsync(client, admin, "off.teacher@example.com")).GetProperty("id").GetGuid();
        var token = await client.LoginForTokenAsync("off.teacher@example.com", NewPassword);

        var off = await OkAsync(await SendAsync(client, HttpMethod.Patch, $"/api/v1/admin/teachers/{id}", admin, new { isActive = false }));
        Assert.Equal("Suspended", off.GetProperty("status").GetString());
        var login = await client.LoginAsync("off.teacher@example.com", NewPassword);
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.Equal("ACCOUNT_SUSPENDED", (await login.JsonAsync()).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/teacher/classes", token)).StatusCode);
        // The admin still sees their pages.
        await OkAsync(await client.GetAsync($"/api/v1/admin/teachers/{id}/classes", admin));
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(client, HttpMethod.Patch, $"/api/v1/admin/teachers/{id}", admin, new { isActive = false })).StatusCode);

        var on = await OkAsync(await SendAsync(client, HttpMethod.Patch, $"/api/v1/admin/teachers/{id}", admin, new { isActive = true }));
        Assert.Equal("Active", on.GetProperty("status").GetString());
        await client.LoginForTokenAsync("off.teacher@example.com", NewPassword);
    }

    [Fact]
    public async Task Only_a_teacher_without_work_can_be_deleted()
    {
        var (factory, client, admin) = await SeededAsync();
        await using var _ = factory;
        var id = (await AddTeacherAsync(client, admin, "mistake.teacher@example.com")).GetProperty("id").GetGuid();
        await client.LoginForTokenAsync("mistake.teacher@example.com", NewPassword);

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/teachers/{id}", admin)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/admin/teachers/{id}", admin)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.LoginAsync("mistake.teacher@example.com", NewPassword)).StatusCode);

        var mona = await TeacherIdAsync(client, admin, TeacherWorkspaceSeed.ArabicTeacherEmail);
        var refused = await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/teachers/{mona}", admin);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("TEACHER_HAS_WORK", (await refused.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task The_admin_manages_a_teachers_classes_and_grades()
    {
        var (factory, client, admin) = await SeededAsync();
        await using var _ = factory;
        var id = await TeacherIdAsync(client, admin, TeacherWorkspaceSeed.ArabicTeacherEmail);
        var path = $"/api/v1/admin/teachers/{id}";

        var classId = (await OkAsync(await client.GetAsync($"{path}/classes", admin)))[0].GetProperty("id").GetGuid();
        var detail = await OkAsync(await client.GetAsync($"{path}/classes/{classId}", admin));
        var student = detail.GetProperty("students")[0];
        var studentId = student.GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Delete, $"{path}/classes/{classId}/students/{studentId}", admin)).StatusCode);
        var without = await OkAsync(await client.GetAsync($"{path}/classes/{classId}", admin));
        Assert.DoesNotContain(without.GetProperty("students").EnumerateArray(), s => s.GetProperty("id").GetGuid() == studentId);
        var back = await OkAsync(await SendAsync(client, HttpMethod.Post, $"{path}/classes/{classId}/students", admin, new { email = student.GetProperty("email").GetString() }));
        Assert.Contains(back.GetProperty("students").EnumerateArray(), s => s.GetProperty("id").GetGuid() == studentId);

        var renewed = await OkAsync(await SendAsync(client, HttpMethod.Post, $"{path}/classes/{classId}/code", admin));
        Assert.NotEqual(detail.GetProperty("joinCode").GetString(), renewed.GetProperty("joinCode").GetString());
        var auto = await OkAsync(await SendAsync(client, HttpMethod.Patch, $"{path}/classes/{classId}", admin, new { autoAccept = !detail.GetProperty("autoAccept").GetBoolean() }));
        Assert.NotEqual(detail.GetProperty("autoAccept").GetBoolean(), auto.GetProperty("autoAccept").GetBoolean());

        // A submitted piece of work gets a grade, then another one; the due date moves.
        JsonElement work = default;
        JsonElement handedIn = default;
        foreach (var a in (await OkAsync(await client.GetAsync($"{path}/assignments", admin))).EnumerateArray())
        {
            var one = await OkAsync(await client.GetAsync($"{path}/assignments/{a.GetProperty("id").GetGuid()}", admin));
            var row = one.GetProperty("students").EnumerateArray().FirstOrDefault(s => s.GetProperty("submittedUtc").ValueKind != JsonValueKind.Null);
            if (row.ValueKind == JsonValueKind.Undefined) continue;
            (work, handedIn) = (one, row);
            break;
        }
        Assert.NotEqual(JsonValueKind.Undefined, work.ValueKind);
        var assignmentId = work.GetProperty("id").GetGuid();
        var who = handedIn.GetProperty("studentId").GetGuid();
        foreach (var score in new[] { 5, 7 })
        {
            var graded = await OkAsync(await SendAsync(client, HttpMethod.Post, $"{path}/assignments/{assignmentId}/students/{who}/grade", admin,
                new { score, feedback = "Checked by the school admin." }));
            var mine = graded.GetProperty("students").EnumerateArray().Single(s => s.GetProperty("studentId").GetGuid() == who);
            Assert.Equal(score, mine.GetProperty("score").GetDecimal());
        }
        var due = work.GetProperty("dueUtc").GetDateTime().AddDays(3);
        var moved = await OkAsync(await SendAsync(client, HttpMethod.Patch, $"{path}/assignments/{assignmentId}", admin, new { dueUtc = due }));
        Assert.Equal(due, moved.GetProperty("dueUtc").GetDateTime(), TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Only_admins_manage_teachers()
    {
        var (factory, client, admin) = await SeededAsync();
        await using var _ = factory;
        var id = await TeacherIdAsync(client, admin, TeacherWorkspaceSeed.ArabicTeacherEmail);
        var teacher = await client.LoginForTokenAsync(TeacherWorkspaceSeed.TeacherEmail);

        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Patch, $"/api/v1/admin/teachers/{id}", teacher, new { isActive = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/teachers/{id}", teacher)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Post, "/api/v1/admin/teachers", teacher, new { })).StatusCode);
    }
}
