using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using JuniorHub.Application.Admin;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Tests.Api;

/// <summary>
/// The Roles &amp; Permissions matrix controls the admin pages (26 Oct 2026): every module of the sidebar with View, Create,
/// Edit, Delete, Approve and Export, saved per role, and checked on every request to api/v1/admin.
/// </summary>
public sealed class AdminPermissionsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private static readonly string[] Actions = ["canView", "canCreate", "canEdit", "canDelete", "canApprove", "canExport"];

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string token, object? body = null) =>
        TracksApiTests.SendAsync(_client, method, path, token, body);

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

    private async Task<List<JsonElement>> RolesAsync(string token) =>
        (await OkAsync(await _client.GetAsync("/api/v1/admin/roles", token))).EnumerateArray().ToList();

    private static object Row(string area, bool view = false, bool create = false, bool edit = false, bool delete = false, bool approve = false, bool export = false) =>
        new { area, canView = view, canCreate = create, canEdit = edit, canDelete = delete, canApprove = approve, canExport = export };

    /// <summary>The owner adds an admin with a custom role; returns the role id, the admin id and the admin's token.</summary>
    private async Task<(Guid RoleId, Guid AdminId, string Token)> RestrictedAdminAsync(string owner, string key, params object[] permissions)
    {
        var role = await OkAsync(await SendAsync(HttpMethod.Post, "/api/v1/admin/roles", owner,
            new { name = $"Limited {key}", description = "Limited", permissions }));
        var roleId = role.GetProperty("id").GetGuid();
        // Modules the request leaves out start with View only; turn them off so the role sees only what the test gives it.
        var off = AdminPermissions.Areas.Where(a => !permissions.Any(p => JsonSerializer.SerializeToElement(p).GetProperty("area").GetString() == a))
            .Select(a => Row(a)).ToList();
        if (off.Count > 0)
            await OkAsync(await SendAsync(HttpMethod.Put, $"/api/v1/admin/roles/{roleId}", owner, new { name = $"Limited {key}", permissions = off }));

        var email = $"limited.{key}@juniorhub.test";
        var admin = await OkAsync(await SendAsync(HttpMethod.Post, "/api/v1/admin/admins", owner,
            new { fullName = $"Limited {key}", email, password = "Limited-pass-1!" }));
        var adminId = admin.GetProperty("id").GetGuid();
        Assert.True((await SendAsync(HttpMethod.Put, $"/api/v1/admin/users/{adminId}/role", owner, new { role = "Admin", customRoleId = roleId })).IsSuccessStatusCode);

        var login = await OkAsync(await _client.PostAsJsonAsync("/api/v1/auth/admin/login", new { email, password = "Limited-pass-1!", rememberMe = false }));
        return (roleId, adminId, login.GetProperty("accessToken").GetString()!);
    }

    [Fact]
    public async Task Every_role_has_its_dashboards_modules_with_six_actions_and_the_system_admin_has_all()
    {
        var owner = await _client.AdminTokenAsync();
        var roles = await RolesAsync(owner);

        // One system role per dashboard (27 Oct 2026); Content Manager is no longer one.
        Assert.Equal(["System Admin", "Mentor / Instructor", "Teacher", "Student"],
            roles.Where(r => r.GetProperty("isSystemRole").GetBoolean()).Select(r => r.GetProperty("name").GetString()));
        foreach (var role in roles)
        {
            var areas = role.GetProperty("permissions").EnumerateArray().Select(p => p.GetProperty("area").GetString()!).ToList();
            Assert.Equal(DashboardPermissions.AreasOf(Enum.Parse<RoleAudience>(role.GetProperty("audience").GetString()!)), areas);
            Assert.All(role.GetProperty("permissions").EnumerateArray(), p => Assert.All(Actions, a => Assert.True(p.TryGetProperty(a, out _))));
        }

        var admin = roles.First();
        Assert.Equal("System Admin", admin.GetProperty("name").GetString());
        Assert.All(admin.GetProperty("permissions").EnumerateArray(), p => Assert.All(Actions, a => Assert.True(p.GetProperty(a).GetBoolean())));
    }

    [Fact]
    public async Task Create_approve_and_export_are_saved_and_audited()
    {
        var owner = await _client.AdminTokenAsync();
        var id = (await OkAsync(await SendAsync(HttpMethod.Post, "/api/v1/admin/roles", owner, new { name = "Content Manager", description = "Curriculum" })))
            .GetProperty("id").GetGuid();

        await OkAsync(await SendAsync(HttpMethod.Put, $"/api/v1/admin/roles/{id}", owner, new
        {
            name = "Content Manager",
            permissions = new[] { Row("Certificates", view: true, create: true, approve: true, export: true), Row("Rewards", view: true, delete: true) },
        }));

        var after = (await RolesAsync(owner)).Single(r => r.GetProperty("id").GetGuid() == id).GetProperty("permissions").EnumerateArray().ToList();
        var certificates = after.Single(p => p.GetProperty("area").GetString() == "Certificates");
        Assert.True(certificates.GetProperty("canCreate").GetBoolean());
        Assert.True(certificates.GetProperty("canApprove").GetBoolean());
        Assert.True(certificates.GetProperty("canExport").GetBoolean());
        Assert.False(certificates.GetProperty("canEdit").GetBoolean());
        Assert.True(after.Single(p => p.GetProperty("area").GetString() == "Rewards").GetProperty("canDelete").GetBoolean());
        // Modules left out of the request keep their rows.
        Assert.Equal(AdminPermissions.Areas.Count, after.Count);

        var audit = await OkAsync(await _client.GetAsync("/api/v1/admin/audit?module=Roles", owner));
        Assert.Contains(audit.GetProperty("items").EnumerateArray(), e => e.GetProperty("action").GetString() == $"PUT /api/v1/admin/roles/{id}");
    }

    [Fact]
    public async Task An_admin_with_a_restricted_role_gets_403_on_what_the_role_does_not_allow()
    {
        var owner = await _client.AdminTokenAsync();
        var (roleId, _, limited) = await RestrictedAdminAsync(owner, "students",
            Row("Student Management", view: true), Row("Pending Requests", view: true));

        await OkAsync(await _client.GetAsync("/api/v1/admin/students", limited));
        await OkAsync(await _client.GetAsync("/api/v1/admin/approvals", limited));
        await AssertErrorAsync(await _client.GetAsync("/api/v1/admin/squads", limited), HttpStatusCode.Forbidden, "PERMISSION_DENIED");
        await AssertErrorAsync(await _client.GetAsync("/api/v1/admin/settings", limited), HttpStatusCode.Forbidden, "PERMISSION_DENIED");
        await AssertErrorAsync(await _client.GetAsync("/api/v1/admin/reports/export?period=month", limited), HttpStatusCode.Forbidden, "PERMISSION_DENIED");
        await AssertErrorAsync(await SendAsync(HttpMethod.Post, "/api/v1/admin/students", limited, new { }), HttpStatusCode.Forbidden, "PERMISSION_DENIED");
        await AssertErrorAsync(await SendAsync(HttpMethod.Post, $"/api/v1/admin/approvals/{Guid.NewGuid()}/approve", limited),
            HttpStatusCode.Forbidden, "PERMISSION_DENIED");

        var mine = await OkAsync(await _client.GetAsync("/api/v1/admin/me/permissions", limited));
        Assert.False(mine.GetProperty("fullAccess").GetBoolean());
        Assert.Equal("Limited students", mine.GetProperty("roleName").GetString());
        var approvals = mine.GetProperty("permissions").EnumerateArray().Single(p => p.GetProperty("area").GetString() == "Pending Requests");
        Assert.False(approvals.GetProperty("canApprove").GetBoolean());

        // The owner turns Approve on: the request now reaches the endpoint (404, there is no such request).
        await OkAsync(await SendAsync(HttpMethod.Put, $"/api/v1/admin/roles/{roleId}", owner,
            new { name = "Limited students", permissions = new[] { Row("Pending Requests", view: true, approve: true) } }));
        var approve = await SendAsync(HttpMethod.Post, $"/api/v1/admin/approvals/{Guid.NewGuid()}/approve", limited);
        Assert.NotEqual(HttpStatusCode.Forbidden, approve.StatusCode);

        // The refused request is in the audit log.
        var audit = await OkAsync(await _client.GetAsync("/api/v1/admin/audit?module=Students", owner));
        Assert.Contains(audit.GetProperty("items").EnumerateArray(), e => e.GetProperty("statusCode").GetInt32() == 403);
    }

    [Fact]
    public async Task Nobody_is_locked_out()
    {
        var owner = await _client.AdminTokenAsync();
        var roles = await RolesAsync(owner);
        var systemAdmin = roles.Single(r => r.GetProperty("name").GetString() == "System Admin").GetProperty("id").GetGuid();

        // The System Admin role always keeps full access.
        await AssertErrorAsync(await SendAsync(HttpMethod.Put, $"/api/v1/admin/roles/{systemAdmin}", owner,
            new { name = "System Admin", permissions = new[] { Row("Roles & Permissions", view: true) } }), HttpStatusCode.Conflict, "SYSTEM_ADMIN_LOCKED");

        // The owner cannot change their own role, and nobody can change the owner's.
        var me = (await OkAsync(await _client.GetAsync("/api/v1/admin/admins", owner)))[0].GetProperty("id").GetGuid();
        await AssertErrorAsync(await SendAsync(HttpMethod.Put, $"/api/v1/admin/users/{me}/role", owner, new { role = "Admin", customRoleId = (Guid?)null }),
            HttpStatusCode.Conflict, "CANNOT_CHANGE_OWN_ROLE");

        // An admin who may edit roles cannot widen their own role, nor assign admin roles.
        var (roleId, adminId, limited) = await RestrictedAdminAsync(owner, "roles", Row("Roles & Permissions", view: true, create: true, edit: true));
        await AssertErrorAsync(await SendAsync(HttpMethod.Put, $"/api/v1/admin/roles/{roleId}", limited,
            new { name = "Limited roles", permissions = new[] { Row("System Settings", view: true, edit: true) } }), HttpStatusCode.Conflict, "OWN_ROLE");
        await AssertErrorAsync(await SendAsync(HttpMethod.Put, $"/api/v1/admin/users/{me}/role", limited, new { role = "Admin", customRoleId = roleId }),
            HttpStatusCode.Conflict, "OWNER_ROLE_LOCKED");

        // A role in use cannot be deleted: its admins would fall back to full access.
        await AssertErrorAsync(await SendAsync(HttpMethod.Delete, $"/api/v1/admin/roles/{roleId}", owner), HttpStatusCode.Conflict, "ROLE_IN_USE");

        // Back to System Admin, the admin can do everything again.
        Assert.True((await SendAsync(HttpMethod.Put, $"/api/v1/admin/users/{adminId}/role", owner, new { role = "Admin", customRoleId = systemAdmin })).IsSuccessStatusCode);
        await OkAsync(await _client.GetAsync("/api/v1/admin/settings", limited));
        Assert.True((await OkAsync(await _client.GetAsync("/api/v1/admin/me/permissions", limited))).GetProperty("fullAccess").GetBoolean());
        Assert.True((await SendAsync(HttpMethod.Delete, $"/api/v1/admin/roles/{roleId}", owner)).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Unknown_modules_are_refused()
    {
        var owner = await _client.AdminTokenAsync();
        var role = (await RolesAsync(owner)).Single(r => r.GetProperty("name").GetString() == "Mentor / Instructor");
        await AssertErrorAsync(await SendAsync(HttpMethod.Put, $"/api/v1/admin/roles/{role.GetProperty("id").GetGuid()}", owner,
            new { name = "Mentor / Instructor", permissions = new[] { Row("Spaceships", view: true) } }), HttpStatusCode.BadRequest, "UNKNOWN_MODULE");
    }

    [Fact]
    public void Every_admin_endpoint_belongs_to_a_module()
    {
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>() is not null)
            .Where(e => e.RoutePattern.RawText?.StartsWith("api/v1/admin", StringComparison.OrdinalIgnoreCase) == true)
            .ToList();
        Assert.NotEmpty(endpoints);

        var unmapped = endpoints
            .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"]).Select(m => (m, e.RoutePattern.RawText!)))
            .Where(x => AdminPermissions.Resolve(x.m, "/" + x.Item2) is { Exempt: false, Area: null })
            .Select(x => $"{x.m} {x.Item2}")
            .ToList();
        Assert.Empty(unmapped);
    }

    [Theory]
    [InlineData("GET", "/api/v1/admin/students", "Student Management", AdminAction.View)]
    [InlineData("POST", "/api/v1/admin/students", "Student Management", AdminAction.Create)]
    [InlineData("PUT", "/api/v1/admin/squads/0b6f86aa-0000-0000-0000-000000000000/monitor", "Squads", AdminAction.Edit)]
    [InlineData("DELETE", "/api/v1/admin/use-cases/0b6f86aa-0000-0000-0000-000000000000", "Squads", AdminAction.Delete)]
    [InlineData("POST", "/api/v1/admin/mentor-requests/0b6f86aa-0000-0000-0000-000000000000/reject", "Pending Requests", AdminAction.Approve)]
    [InlineData("POST", "/api/v1/admin/certificates/0b6f86aa-0000-0000-0000-000000000000/revoke", "Certificates", AdminAction.Approve)]
    [InlineData("GET", "/api/v1/admin/rewards/ledger/export", "Rewards", AdminAction.Export)]
    [InlineData("GET", "/api/v1/admin/audit/export", "Security", AdminAction.Export)]
    [InlineData("PUT", "/api/v1/admin/me/password", "User Profile", AdminAction.Edit)]
    [InlineData("PUT", "/api/v1/admin/grammar/topics/order", "Grammar Coach", AdminAction.Edit)]
    public void Requests_map_to_a_module_and_an_action(string method, string path, string area, AdminAction action)
    {
        var resolved = AdminPermissions.Resolve(method, path);
        Assert.False(resolved.Exempt);
        Assert.Equal(area, resolved.Area);
        Assert.Equal(action, resolved.Action);
    }
}
