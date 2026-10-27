using System.Net;
using System.Text.Json;
using JuniorHub.Application.Admin;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Tests.Api;

/// <summary>
/// The Roles &amp; Permissions matrix controls the other dashboards (27 Oct 2026): what the admin turns off for the Mentor /
/// Instructor, Teacher or Student role answers 403 on that dashboard at once, and me/permissions tells the dashboard what to hide.
/// </summary>
public sealed class DashboardPermissionsApiTests
{
    private const string MentorEmail = "sara.elmasry@mentors.juniorhub.demo";

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }

    private static async Task AssertDeniedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("PERMISSION_DENIED", (await response.JsonAsync()).GetProperty("code").GetString());
    }

    private static async Task<(ApiFactory Factory, HttpClient Client, string Admin)> StartAsync()
    {
        var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        using (var fill = factory.Services.CreateScope())
            await new TeacherWorkspaceSeed(fill.ServiceProvider.GetRequiredService<JuniorHubDbContext>(), TimeProvider.System).FillAsync(CancellationToken.None);
        return (factory, client, await client.AdminTokenAsync());
    }

    private static async Task<JsonElement> RoleAsync(HttpClient client, string admin, string name) =>
        (await OkAsync(await client.GetAsync("/api/v1/admin/roles", admin))).EnumerateArray().Single(r => r.GetProperty("name").GetString() == name);

    /// <summary>Saves one module of a dashboard role with these rights (the others stay).</summary>
    private static async Task SetAsync(HttpClient client, string admin, string role, string area, bool view, bool create = true)
    {
        var id = (await RoleAsync(client, admin, role)).GetProperty("id").GetGuid();
        await OkAsync(await TracksApiTests.SendAsync(client, HttpMethod.Put, $"/api/v1/admin/roles/{id}", admin, new
        {
            name = role,
            permissions = new[] { new { area, canView = view, canCreate = create, canEdit = true, canDelete = true, canApprove = true, canExport = true } },
        }));
    }

    private static JsonElement Module(JsonElement permissions, string area) =>
        permissions.GetProperty("permissions").EnumerateArray().Single(p => p.GetProperty("area").GetString() == area);

    [Fact]
    public async Task Each_dashboard_has_its_role_with_its_pages_open_by_default()
    {
        var (factory, client, admin) = await StartAsync();
        await using var _ = factory;

        var teacher = await RoleAsync(client, admin, "Teacher");
        Assert.Equal("Teacher", teacher.GetProperty("audience").GetString());
        Assert.Contains(teacher.GetProperty("permissions").EnumerateArray(), p => p.GetProperty("area").GetString() == "My Classes");
        Assert.All(teacher.GetProperty("permissions").EnumerateArray(), p => Assert.True(p.GetProperty("canView").GetBoolean()));
        Assert.Contains(" Users", teacher.GetProperty("meta").GetString());
        Assert.Equal("Student", (await RoleAsync(client, admin, "Student")).GetProperty("audience").GetString());
        Assert.Equal("Mentor", (await RoleAsync(client, admin, "Mentor / Instructor")).GetProperty("audience").GetString());

        var student = await client.LoginWithTrackAsync();
        var mine = await OkAsync(await client.GetAsync("/api/v1/me/permissions", student));
        Assert.Equal("Student", mine.GetProperty("role").GetString());
        Assert.True(Module(mine, "AI Interview").GetProperty("canView").GetBoolean());
    }

    [Fact]
    public async Task A_teacher_loses_a_page_the_admin_turns_off_and_gets_it_back()
    {
        var (factory, client, admin) = await StartAsync();
        await using var _ = factory;
        var teacher = await client.LoginForTokenAsync(TeacherWorkspaceSeed.TeacherEmail);
        await OkAsync(await client.GetAsync("/api/v1/teacher/messages", teacher));

        await SetAsync(client, admin, "Teacher", "Messages", view: false);
        await AssertDeniedAsync(await client.GetAsync("/api/v1/teacher/messages", teacher));
        await AssertDeniedAsync(await client.GetAsync("/api/v1/chat/conversations", teacher));
        await OkAsync(await client.GetAsync("/api/v1/teacher/dashboard", teacher));
        await OkAsync(await client.GetAsync("/api/v1/teacher/settings", teacher)); // never in the matrix
        Assert.False(Module(await OkAsync(await client.GetAsync("/api/v1/me/permissions", teacher)), "Messages").GetProperty("canView").GetBoolean());

        // The admin still sees the teacher's messages, and the other dashboards keep their chat.
        var teacherId = (await OkAsync(await client.GetAsync("/api/v1/admin/teachers", admin))).GetProperty("teachers").EnumerateArray()
            .Single(t => t.GetProperty("email").GetString() == TeacherWorkspaceSeed.TeacherEmail).GetProperty("id").GetGuid();
        await OkAsync(await client.GetAsync($"/api/v1/admin/teachers/{teacherId}/messages", admin));
        await OkAsync(await client.GetAsync("/api/v1/chat/conversations", await client.LoginWithTrackAsync()));

        await SetAsync(client, admin, "Teacher", "Messages", view: true);
        await OkAsync(await client.GetAsync("/api/v1/teacher/messages", teacher));
    }

    [Fact]
    public async Task One_action_can_be_turned_off_on_its_own()
    {
        var (factory, client, admin) = await StartAsync();
        await using var _ = factory;
        var mentor = await client.LoginForTokenAsync(MentorEmail);

        await SetAsync(client, admin, "Mentor / Instructor", "Announcements", view: true, create: false);
        await OkAsync(await client.GetAsync("/api/v1/monitor/announcements", mentor));
        await AssertDeniedAsync(await TracksApiTests.SendAsync(client, HttpMethod.Post, "/api/v1/monitor/announcements", mentor, new { title = "Hi", body = "Hello" }));
        await OkAsync(await client.GetAsync("/api/v1/monitor/settings", mentor));
    }

    [Fact]
    public async Task A_student_loses_a_page_the_admin_turns_off()
    {
        var (factory, client, admin) = await StartAsync();
        await using var _ = factory;
        var student = await client.LoginWithTrackAsync();
        var path = "/api/v1/discovery/interviews/current";
        Assert.NotEqual(HttpStatusCode.Forbidden, (await client.GetAsync(path, student)).StatusCode);

        await SetAsync(client, admin, "Student", "AI Interview", view: false);
        await AssertDeniedAsync(await client.GetAsync(path, student));
        await OkAsync(await client.GetAsync("/api/v1/me", student));
        await OkAsync(await client.GetAsync("/api/v1/hub", student));
    }

    [Fact]
    public async Task Dashboard_roles_keep_their_names_and_are_not_given_to_admins()
    {
        var (factory, client, admin) = await StartAsync();
        await using var _ = factory;
        var student = await RoleAsync(client, admin, "Student");
        var id = student.GetProperty("id").GetGuid();

        var rename = await TracksApiTests.SendAsync(client, HttpMethod.Put, $"/api/v1/admin/roles/{id}", admin, new { name = "Learners" });
        Assert.Equal(HttpStatusCode.Conflict, rename.StatusCode);
        var unknown = await TracksApiTests.SendAsync(client, HttpMethod.Put, $"/api/v1/admin/roles/{id}", admin, new
        {
            name = "Student",
            permissions = new[] { new { area = "Security", canView = true, canCreate = true, canEdit = true, canDelete = true, canApprove = true, canExport = true } },
        });
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);

        var newAdmin = await OkAsync(await TracksApiTests.SendAsync(client, HttpMethod.Post, "/api/v1/admin/admins", admin,
            new { fullName = "Second Admin", email = "second.admin@example.com", password = "Second-pass-1!" }));
        var assign = await TracksApiTests.SendAsync(client, HttpMethod.Put, $"/api/v1/admin/users/{newAdmin.GetProperty("id").GetGuid()}/role", admin,
            new { role = "Admin", customRoleId = id });
        Assert.Equal(HttpStatusCode.BadRequest, assign.StatusCode);
    }

    /// <summary>The pages of the mentor and teacher dashboards that are not in the matrix: the account itself.</summary>
    private static readonly string[] Open =
    [
        "api/v1/monitor/me", "api/v1/monitor/settings", "api/v1/teacher/me", "api/v1/teacher/settings", "api/v1/teacher/password",
    ];

    [Fact]
    public async Task Every_mentor_and_teacher_endpoint_belongs_to_a_module_of_its_dashboard()
    {
        await using var factory = new ApiFactory();
        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>() is not null)
            .Select(e => e.RoutePattern.RawText!)
            .ToList();

        var unmapped = routes
            .Select(r => (r, Audience: r.StartsWith("api/v1/monitor/", StringComparison.OrdinalIgnoreCase) ? RoleAudience.Mentor
                : r.StartsWith("api/v1/teacher/", StringComparison.OrdinalIgnoreCase) ? RoleAudience.Teacher : (RoleAudience?)null))
            .Where(x => x.Audience is not null && !Open.Any(o => x.r.StartsWith(o, StringComparison.OrdinalIgnoreCase)))
            .Where(x => DashboardPermissions.Resolve(x.Audience!.Value, "GET", "/" + x.r).Area is null)
            .Select(x => x.r)
            .ToList();
        Assert.Empty(unmapped);
    }
}
