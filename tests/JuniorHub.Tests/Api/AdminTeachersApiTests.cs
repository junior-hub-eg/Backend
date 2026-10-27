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
}
