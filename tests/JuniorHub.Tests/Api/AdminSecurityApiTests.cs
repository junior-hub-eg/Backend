using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>Security and audit log of the admin pages (26 Oct 2026).</summary>
public sealed class AdminSecurityApiTests
{
    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }

    private static Task<HttpResponseMessage> AdminLoginAsync(HttpClient client, string password, bool rememberMe = false) =>
        client.PostAsJsonAsync("/api/v1/auth/admin/login", new { email = ApiFactory.AdminEmail, password, rememberMe });

    [Fact]
    public async Task Admin_changes_are_audited_with_module_and_severity()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();

        await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/announcements", admin,
            new { title = "Audit me", body = "Hello", audience = "Everyone" }));
        var missing = Guid.NewGuid();
        var notFound = await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/use-cases/{missing}", admin);
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);

        var page = await OkAsync(await client.GetAsync("/api/v1/admin/audit?pageSize=50", admin));
        var items = page.GetProperty("items").EnumerateArray().ToList();
        Assert.True(page.GetProperty("total").GetInt32() >= 3);

        var created = items.Single(e => e.GetProperty("action").GetString() == "POST /api/v1/admin/announcements");
        Assert.Equal("Announcements", created.GetProperty("module").GetString());
        Assert.Equal("Info", created.GetProperty("severity").GetString());
        Assert.Equal(200, created.GetProperty("statusCode").GetInt32());
        Assert.Equal("Hub Admin", created.GetProperty("actorName").GetString());
        Assert.Equal("Admin", created.GetProperty("actorRole").GetString());

        var failed = items.Single(e => e.GetProperty("action").GetString() == $"DELETE /api/v1/admin/use-cases/{missing}");
        Assert.Equal("Squads", failed.GetProperty("module").GetString());
        Assert.Equal("Warning", failed.GetProperty("severity").GetString());
        Assert.Equal(missing, failed.GetProperty("targetId").GetGuid());

        // The admin sign-in itself is audited, and reads are not.
        Assert.Contains(items, e => e.GetProperty("module").GetString() == "Auth" && e.GetProperty("actorName").GetString() == "Hub Admin");
        Assert.DoesNotContain(items, e => e.GetProperty("action").GetString()!.StartsWith("GET "));

        // Newest first, and the filters work.
        var times = items.Select(e => e.GetProperty("createdUtc").GetDateTime()).ToList();
        Assert.Equal(times.OrderByDescending(t => t), times);
        var onlyAnnouncements = await OkAsync(await client.GetAsync("/api/v1/admin/audit?module=Announcements", admin));
        Assert.All(onlyAnnouncements.GetProperty("items").EnumerateArray(), e => Assert.Equal("Announcements", e.GetProperty("module").GetString()));
        var warnings = await OkAsync(await client.GetAsync("/api/v1/admin/audit?severity=Warning&pageSize=1", admin));
        Assert.Single(warnings.GetProperty("items").EnumerateArray());

        var csv = await client.GetAsync("/api/v1/admin/audit/export?module=Announcements", admin);
        Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
        Assert.Equal("text/csv", csv.Content.Headers.ContentType!.MediaType);
        var text = await csv.Content.ReadAsStringAsync();
        Assert.StartsWith("Time (UTC),Actor", text.TrimStart('﻿'));
        Assert.Contains("POST /api/v1/admin/announcements", text);
    }

    [Fact]
    public async Task Failed_and_successful_logins_are_recorded_and_counted()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();

        var wrong = await AdminLoginAsync(client, "Wrong-password-1!");
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        var unknown = await client.LoginAsync("nobody@juniorhub.test", "Wrong-password-1!");
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        await client.LoginForTokenAsync();
        var admin = await client.AdminTokenAsync();

        var failed = (await OkAsync(await client.GetAsync("/api/v1/admin/security/logins?succeeded=false", admin)))
            .GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, failed.Count);
        var adminFailure = failed.Single(a => a.GetProperty("email").GetString() == ApiFactory.AdminEmail);
        Assert.Equal("INVALID_CREDENTIALS", adminFailure.GetProperty("failureReason").GetString());
        Assert.True(adminFailure.GetProperty("adminLogin").GetBoolean());
        Assert.Equal("Admin", adminFailure.GetProperty("role").GetString());
        Assert.Contains(failed, a => a.GetProperty("email").GetString() == "nobody@juniorhub.test"
            && a.GetProperty("userId").ValueKind == JsonValueKind.Null);

        var succeeded = (await OkAsync(await client.GetAsync("/api/v1/admin/security/logins?succeeded=true", admin)))
            .GetProperty("items").EnumerateArray().ToList();
        Assert.Contains(succeeded, a => a.GetProperty("email").GetString() == ApiFactory.DemoEmail && a.GetProperty("role").GetString() == "Student");
        Assert.Contains(succeeded, a => a.GetProperty("email").GetString() == ApiFactory.AdminEmail);

        var overview = await OkAsync(await client.GetAsync("/api/v1/admin/security/overview", admin));
        Assert.Equal(2, overview.GetProperty("failedLogins24h").GetInt32());
        Assert.True(overview.GetProperty("admins").GetInt32() >= 1);
        Assert.True(overview.GetProperty("adminsSignedInThisWeek").GetInt32() >= 1);
        Assert.Equal(0, overview.GetProperty("activeSessions").GetInt32());
        Assert.Equal(5, overview.GetProperty("lockoutMaxAttempts").GetInt32());
        Assert.Equal(5, overview.GetProperty("lockoutMinutes").GetInt32());

        // Deleting is Critical.
        var before = overview.GetProperty("criticalEvents7d").GetInt32();
        var roles = (await OkAsync(await client.GetAsync("/api/v1/admin/roles", admin))).EnumerateArray().ToList();
        await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/announcements/{Guid.NewGuid()}", admin);
        var role = roles.First(r => r.GetProperty("name").GetString() != "System Admin");
        var permissions = role.GetProperty("permissions").EnumerateArray()
            .Select(p => new { area = p.GetProperty("area").GetString(), canView = true, canEdit = false, canDelete = false }).ToList();
        await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/roles/{role.GetProperty("id").GetGuid()}", admin,
            new { name = role.GetProperty("name").GetString(), permissions }));
        var after = await OkAsync(await client.GetAsync("/api/v1/admin/security/overview", admin));
        Assert.Equal(before + 1, after.GetProperty("criticalEvents7d").GetInt32());
        var roleEvents = await OkAsync(await client.GetAsync("/api/v1/admin/audit?module=Roles", admin));
        Assert.Contains(roleEvents.GetProperty("items").EnumerateArray(), e => e.GetProperty("severity").GetString() == "Critical");
    }

    [Fact]
    public async Task Admin_sessions_are_listed_and_can_be_revoked()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var first = await AdminLoginAsync(client, ApiFactory.AdminPassword, rememberMe: true);
        var cookie = first.RefreshCookie();
        Assert.NotNull(cookie);
        var admin = (await OkAsync(first)).GetProperty("accessToken").GetString()!;
        await OkAsync(await AdminLoginAsync(client, ApiFactory.AdminPassword, rememberMe: true));
        await client.PostAsJsonAsync("/api/v1/auth/login", new { email = ApiFactory.DemoEmail, password = ApiFactory.Password, rememberMe = true });

        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/security/sessions");
        request.Headers.Authorization = new("Bearer", admin);
        request.Headers.Add("Cookie", cookie);
        request.Headers.UserAgent.ParseAdd("SecurityTest/1.0");
        var sessions = (await OkAsync(await client.SendAsync(request))).EnumerateArray().ToList();
        Assert.Equal(2, sessions.Count); // the student's session is not an admin session
        Assert.All(sessions, s => Assert.Equal(ApiFactory.AdminEmail, s.GetProperty("email").GetString()));
        var current = sessions.Single(s => s.GetProperty("isCurrent").GetBoolean());

        var overview = await OkAsync(await client.GetAsync("/api/v1/admin/security/overview", admin));
        Assert.Equal(2, overview.GetProperty("activeSessions").GetInt32());

        var revoked = await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/security/sessions/{current.GetProperty("id").GetGuid()}", admin);
        Assert.Equal(HttpStatusCode.NoContent, revoked.StatusCode);
        var again = await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/security/sessions/{current.GetProperty("id").GetGuid()}", admin);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);

        // The revoked session can no longer refresh.
        var refresh = await client.PostWithCookieAsync("/api/v1/auth/refresh", cookie);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        Assert.Single((await OkAsync(await client.GetAsync("/api/v1/admin/security/sessions", admin))).EnumerateArray());

        var audit = await OkAsync(await client.GetAsync("/api/v1/admin/audit?module=Security&severity=Critical", admin));
        Assert.Contains(audit.GetProperty("items").EnumerateArray(), e => e.GetProperty("action").GetString()!.StartsWith("DELETE"));
    }

    [Fact]
    public async Task The_admin_changes_their_password()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        const string newPassword = "New-admin-password-2!";

        var wrong = await SendAsync(client, HttpMethod.Put, "/api/v1/admin/me/password", admin,
            new { currentPassword = "Not-the-password-1!", newPassword });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Contains("CURRENT_PASSWORD_WRONG", await wrong.Content.ReadAsStringAsync());

        var weak = await SendAsync(client, HttpMethod.Put, "/api/v1/admin/me/password", admin,
            new { currentPassword = ApiFactory.AdminPassword, newPassword = "short" });
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);

        var changed = await SendAsync(client, HttpMethod.Put, "/api/v1/admin/me/password", admin,
            new { currentPassword = ApiFactory.AdminPassword, newPassword });
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await AdminLoginAsync(client, ApiFactory.AdminPassword)).StatusCode);
        var signedIn = await OkAsync(await AdminLoginAsync(client, newPassword));
        var token = signedIn.GetProperty("accessToken").GetString()!;
        var overview = await OkAsync(await client.GetAsync("/api/v1/admin/security/overview", token));
        Assert.NotEqual(JsonValueKind.Null, overview.GetProperty("passwordChangedUtc").ValueKind);
    }

    [Fact]
    public async Task Only_the_admin_can_use_the_security_pages()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginForTokenAsync();

        foreach (var path in new[] { "/api/v1/admin/security/overview", "/api/v1/admin/audit", "/api/v1/admin/security/logins", "/api/v1/admin/security/sessions" })
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path, student)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/security/sessions/{Guid.NewGuid()}", student)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/admin/audit")).StatusCode);

        // The refused attempt is in the audit trail.
        var admin = await client.AdminTokenAsync();
        var audit = await OkAsync(await client.GetAsync("/api/v1/admin/audit?severity=Warning", admin));
        Assert.Contains(audit.GetProperty("items").EnumerateArray(),
            e => e.GetProperty("statusCode").GetInt32() == 403 && e.GetProperty("actorRole").GetString() == "Student");
    }
}
