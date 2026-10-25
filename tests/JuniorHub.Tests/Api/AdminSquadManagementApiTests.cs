using System.Net;
using System.Text.Json;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>Review notes of 25 Oct 2026: the admin sees a squad in full, edits its project and use cases, adds tasks and moves students.</summary>
public sealed class AdminSquadManagementApiTests
{
    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }

    private static async Task<List<JsonElement>> SquadsAsync(HttpClient client, string admin) =>
        (await OkAsync(await client.GetAsync("/api/v1/admin/squads", admin))).EnumerateArray().ToList();

    [Fact]
    public async Task A_squad_in_full_with_its_members_progress()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var active = (await SquadsAsync(client, admin)).First(s => s.GetProperty("status").GetString() == "Active");

        var detail = await OkAsync(await client.GetAsync($"/api/v1/admin/squads/{active.GetProperty("id").GetGuid()}/full", admin));

        Assert.Equal(active.GetProperty("name").GetString(), detail.GetProperty("name").GetString());
        Assert.False(string.IsNullOrWhiteSpace(detail.GetProperty("projectDescription").GetString()));
        var members = detail.GetProperty("members").EnumerateArray().ToList();
        Assert.Equal(active.GetProperty("students").GetInt32(), members.Count);
        Assert.All(members, m =>
        {
            Assert.False(string.IsNullOrWhiteSpace(m.GetProperty("fullName").GetString()));
            Assert.InRange(m.GetProperty("progress").GetDecimal(), 0, 100);
        });
        Assert.NotEmpty(detail.GetProperty("sprints").EnumerateArray());

        // Each student's details: the squad, progress in every track and the last events.
        var student = await OkAsync(await client.GetAsync($"/api/v1/admin/students/{members[0].GetProperty("studentId").GetGuid()}", admin));
        Assert.Equal(active.GetProperty("id").GetGuid(), student.GetProperty("squadId").GetGuid());
        Assert.Equal(JsonValueKind.Array, student.GetProperty("recentActivity").ValueKind);
        Assert.All(student.GetProperty("tracks").EnumerateArray(), t => Assert.InRange(t.GetProperty("progress").GetDecimal(), 0, 100));

        var missing = await client.GetAsync($"/api/v1/admin/squads/{Guid.NewGuid()}/full", admin);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task The_admin_edits_the_project_and_its_use_cases_and_the_squad_reads_them()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var active = (await SquadsAsync(client, admin)).First(s => s.GetProperty("status").GetString() == "Active");
        var squadId = active.GetProperty("id").GetGuid();

        var edited = await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/squads/{squadId}/project", admin,
            new { projectTitle = "Class Library App", projectDescription = "Borrow and return the class books." }));
        Assert.Equal("Class Library App", edited.GetProperty("projectTitle").GetString());
        Assert.Equal(active.GetProperty("name").GetString(), edited.GetProperty("name").GetString());

        var invalid = await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/use-cases", admin, new { title = "" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var added = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/use-cases", admin, new
        {
            title = "Borrow a book", actor = "Student", description = "A student borrows a book from the class library.",
            preconditions = "The student is signed in.", mainFlow = "Open the library\nPick a book\nPress Borrow",
            acceptanceCriteria = "The book shows as borrowed", role = "Backend",
        }));
        Assert.Equal("Borrow a book", added.GetProperty("title").GetString());
        Assert.Equal("Backend", added.GetProperty("role").GetString());
        var second = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/use-cases", admin,
            new { title = "Return a book", actor = "Student" }));
        Assert.True(second.GetProperty("sortOrder").GetInt32() > added.GetProperty("sortOrder").GetInt32());

        var updated = await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/use-cases/{added.GetProperty("id").GetGuid()}", admin,
            new { title = "Borrow a book", actor = "Teacher", mainFlow = "Open\nBorrow" }));
        Assert.Equal("Teacher", updated.GetProperty("actor").GetString());
        Assert.Equal(JsonValueKind.Null, updated.GetProperty("role").ValueKind);

        var deleted = await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/use-cases/{second.GetProperty("id").GetGuid()}", admin);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        var detail = await OkAsync(await client.GetAsync($"/api/v1/admin/squads/{squadId}/full", admin));
        Assert.Equal("Borrow a book", Assert.Single(detail.GetProperty("useCases").EnumerateArray()).GetProperty("title").GetString());

        // A member of the squad reads them.
        var memberId = detail.GetProperty("members")[0].GetProperty("studentId").GetGuid();
        var email = (await OkAsync(await client.GetAsync($"/api/v1/admin/students/{memberId}", admin))).GetProperty("email").GetString()!;
        var student = await client.LoginForTokenAsync(email);
        var mine = await OkAsync(await client.GetAsync("/api/v1/interns/project/use-cases", student));
        Assert.Equal("Borrow a book", Assert.Single(mine.EnumerateArray()).GetProperty("title").GetString());
    }

    [Fact]
    public async Task The_admin_adds_a_task_for_a_member_and_moves_a_student_to_another_squad()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var squads = await SquadsAsync(client, admin);
        var from = squads.First(s => s.GetProperty("status").GetString() == "Active");
        var fromId = from.GetProperty("id").GetGuid();
        var before = await OkAsync(await client.GetAsync($"/api/v1/admin/squads/{fromId}/full", admin));
        var member = before.GetProperty("members")[0];
        var studentId = member.GetProperty("studentId").GetGuid();

        var withTask = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{fromId}/tasks", admin,
            new { title = "Write the README", assigneeStudentId = studentId, storyPoints = 2 }));
        var after = withTask.GetProperty("members").EnumerateArray().Single(m => m.GetProperty("studentId").GetGuid() == studentId);
        Assert.Equal(member.GetProperty("tasksTotal").GetInt32() + 1, after.GetProperty("tasksTotal").GetInt32());
        var task = withTask.GetProperty("tasks").EnumerateArray().Single(t => t.GetProperty("title").GetString() == "Write the README");
        Assert.Equal("ToDo", task.GetProperty("status").GetString());
        Assert.Equal(2, task.GetProperty("storyPoints").GetInt32());
        Assert.Equal(member.GetProperty("fullName").GetString(), task.GetProperty("assigneeName").GetString());
        var stranger = await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{fromId}/tasks", admin,
            new { title = "x", assigneeStudentId = Guid.NewGuid() });
        Assert.Equal("NOT_A_SQUAD_MEMBER", (await stranger.JsonAsync()).GetProperty("code").GetString());

        var to = squads.First(s => s.GetProperty("id").GetGuid() != fromId && s.GetProperty("status").GetString() != "Completed");
        var toId = to.GetProperty("id").GetGuid();
        var moved = await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/students/{studentId}/move-squad", admin, new { squadId = toId }));
        Assert.Contains(moved.GetProperty("squad").GetProperty("members").EnumerateArray(), m => m.GetProperty("studentId").GetGuid() == studentId);
        var old = await OkAsync(await client.GetAsync($"/api/v1/admin/squads/{fromId}/full", admin));
        Assert.DoesNotContain(old.GetProperty("members").EnumerateArray(), m => m.GetProperty("studentId").GetGuid() == studentId);

        var again = await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/students/{studentId}/move-squad", admin, new { squadId = toId });
        Assert.Equal("ALREADY_IN_THIS_SQUAD", (await again.JsonAsync()).GetProperty("code").GetString());

        var removed = await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/students/{studentId}/move-squad", admin, new { squadId = (Guid?)null }));
        Assert.Equal(JsonValueKind.Null, removed.GetProperty("squad").ValueKind);
        var notIn = await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/students/{studentId}/move-squad", admin, new { squadId = (Guid?)null });
        Assert.Equal("NOT_IN_A_SQUAD", (await notIn.JsonAsync()).GetProperty("code").GetString());
    }
}
