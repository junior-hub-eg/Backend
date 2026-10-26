using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace JuniorHub.Tests.Api;

/// <summary>
/// The admin pages (23 Oct 2026): an Admin account seeded from the server settings, its own login endpoint,
/// and api/v1/admin behind the Admin role.
/// </summary>
public sealed class AdminApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string MentorEmail = "sara.elmasry@mentors.juniorhub.demo";
    private readonly HttpClient _client = factory.CreateApiClient();

    private Task<HttpResponseMessage> AdminLoginAsync(string email = ApiFactory.AdminEmail, string password = ApiFactory.AdminPassword, bool rememberMe = false) =>
        _client.PostAsJsonAsync("/api/v1/auth/admin/login", new { email, password, rememberMe });

    private async Task<string> AdminTokenAsync()
    {
        var response = await AdminLoginAsync();
        response.EnsureSuccessStatusCode();
        return (await response.JsonAsync()).GetProperty("accessToken").GetString()!;
    }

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

    // ---------- Login ----------

    [Fact]
    public async Task The_admin_signs_in_on_the_admin_login()
    {
        var body = await OkAsync(await AdminLoginAsync());

        Assert.Equal("Admin", body.GetProperty("role").GetString());
        Assert.Equal("Hub Admin", body.GetProperty("admin").GetProperty("fullName").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("student").ValueKind);
    }

    [Fact]
    public async Task Students_and_mentors_cannot_use_the_admin_login()
    {
        await AssertErrorAsync(await AdminLoginAsync(ApiFactory.DemoEmail, ApiFactory.Password), HttpStatusCode.Forbidden, "NOT_AN_ADMIN");
        await AssertErrorAsync(await AdminLoginAsync(MentorEmail, ApiFactory.Password), HttpStatusCode.Forbidden, "NOT_AN_ADMIN");
        await AssertErrorAsync(await AdminLoginAsync(ApiFactory.AdminEmail, "Wrong-password-1!"), HttpStatusCode.Unauthorized, "INVALID_CREDENTIALS");
    }

    [Fact]
    public async Task The_main_login_does_not_sign_the_admin_in()
    {
        // The admin system is separate (26 Oct 2026): the admin signs in only on the admin login.
        await AssertErrorAsync(await _client.LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword), HttpStatusCode.Unauthorized, "INVALID_CREDENTIALS");
    }

    [Fact]
    public async Task A_remembered_admin_session_refreshes_as_admin()
    {
        var login = await AdminLoginAsync(rememberMe: true);
        login.EnsureSuccessStatusCode();

        var refreshed = await OkAsync(await _client.PostWithCookieAsync("/api/v1/auth/refresh", login.RefreshCookie()));

        Assert.Equal("Admin", refreshed.GetProperty("role").GetString());
    }

    [Fact]
    public async Task The_seeded_admin_is_the_owner()
    {
        var body = await OkAsync(await AdminLoginAsync());

        Assert.True(body.GetProperty("admin").GetProperty("isOwner").GetBoolean());
    }

    // ---------- Admins (only the owner adds them, 23 Oct 2026) ----------

    [Fact]
    public async Task The_owner_adds_an_admin_who_can_sign_in_but_cannot_add_admins()
    {
        var owner = await AdminTokenAsync();
        var request = new { fullName = "Second Admin", email = "Second.Admin@JuniorHub.Test", password = "Second-pass-1!" };

        var created = await OkAsync(await SendAsync(HttpMethod.Post, "/api/v1/admin/admins", owner, request));
        Assert.Equal("second.admin@juniorhub.test", created.GetProperty("email").GetString());
        Assert.False(created.GetProperty("isOwner").GetBoolean());

        var admins = await OkAsync(await _client.GetAsync("/api/v1/admin/admins", owner));
        Assert.Equal(ApiFactory.AdminEmail, admins[0].GetProperty("email").GetString()); // the owner first
        Assert.Contains(admins.EnumerateArray(), a => a.GetProperty("email").GetString() == "second.admin@juniorhub.test");

        // The new admin signs in on the admin login and uses the admin pages...
        var login = await OkAsync(await AdminLoginAsync("second.admin@juniorhub.test", "Second-pass-1!"));
        Assert.False(login.GetProperty("admin").GetProperty("isOwner").GetBoolean());
        var second = login.GetProperty("accessToken").GetString()!;
        await OkAsync(await _client.GetAsync("/api/v1/admin/overview", second));

        // ...but cannot add or list admins.
        await AssertErrorAsync(await SendAsync(HttpMethod.Post, "/api/v1/admin/admins", second, request with { email = "third@juniorhub.test" }),
            HttpStatusCode.Forbidden, "NOT_THE_OWNER");
        await AssertErrorAsync(await _client.GetAsync("/api/v1/admin/admins", second), HttpStatusCode.Forbidden, "NOT_THE_OWNER");

        await AssertErrorAsync(await SendAsync(HttpMethod.Post, "/api/v1/admin/admins", owner, request), HttpStatusCode.Conflict, "EMAIL_TAKEN");
        await AssertErrorAsync(await SendAsync(HttpMethod.Post, "/api/v1/admin/admins", owner, request with { email = "weak@juniorhub.test", password = "weak" }),
            HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task Students_cannot_add_admins()
    {
        var student = await _client.LoginForTokenAsync();
        var response = await SendAsync(HttpMethod.Post, "/api/v1/admin/admins", student, new { fullName = "X", email = "x@juniorhub.test", password = "Some-pass-1!" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ---------- Access ----------

    [Theory]
    [InlineData("/api/v1/admin/overview")]
    [InlineData("/api/v1/admin/students")]
    [InlineData("/api/v1/admin/squads")]
    [InlineData("/api/v1/admin/mentors")]
    [InlineData("/api/v1/admin/tracks")]
    public async Task Only_the_admin_can_open_the_admin_endpoints(string path)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(path)).StatusCode);

        var student = await _client.LoginForTokenAsync();
        await AssertErrorAsync(await _client.GetAsync(path, student), HttpStatusCode.Forbidden, "FORBIDDEN");

        var mentor = await _client.LoginForTokenAsync(MentorEmail);
        await AssertErrorAsync(await _client.GetAsync(path, mentor), HttpStatusCode.Forbidden, "FORBIDDEN");

        await OkAsync(await _client.GetAsync(path, await AdminTokenAsync()));
    }

    [Fact]
    public async Task The_admin_cannot_use_the_student_endpoints()
    {
        var admin = await AdminTokenAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/v1/hub", admin)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/v1/monitor/squads", admin)).StatusCode);
    }

    // ---------- Dashboard ----------

    [Fact]
    public async Task The_overview_shows_the_chosen_period()
    {
        var admin = await AdminTokenAsync();
        var week = await OkAsync(await _client.GetAsync("/api/v1/admin/overview", admin));
        var month = await OkAsync(await _client.GetAsync("/api/v1/admin/overview?days=30", admin));
        Assert.Equal(7, week.GetProperty("activity").GetArrayLength());
        Assert.Equal(30, month.GetProperty("activity").GetArrayLength());
        Assert.True(month.GetProperty("activeStudents").GetInt32() >= week.GetProperty("activeStudents").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/api/v1/admin/overview?days=5", admin)).StatusCode);
    }

    [Fact]
    public async Task The_overview_counts_students_squads_reviews_and_levels()
    {
        var admin = await AdminTokenAsync();
        var overview = await OkAsync(await _client.GetAsync("/api/v1/admin/overview", admin));
        var students = await OkAsync(await _client.GetAsync("/api/v1/admin/students", admin));
        var squads = await OkAsync(await _client.GetAsync("/api/v1/admin/squads", admin));

        Assert.Equal(students.GetArrayLength(), overview.GetProperty("totalStudents").GetInt32());
        Assert.InRange(overview.GetProperty("activeStudents").GetInt32(), 0, overview.GetProperty("totalStudents").GetInt32());
        Assert.Equal(squads.EnumerateArray().Count(s => s.GetProperty("status").GetString() == "InReview"),
            overview.GetProperty("pendingReviews").GetInt32());
        Assert.Equal(squads.EnumerateArray().Count(s => s.GetProperty("monitor").ValueKind == JsonValueKind.Null),
            overview.GetProperty("squadsWithoutMonitor").GetInt32());
        Assert.True(overview.GetProperty("averageSquadSize").GetDecimal() > 0);

        var activity = overview.GetProperty("activity");
        Assert.Equal(7, activity.GetArrayLength());
        Assert.All(activity.EnumerateArray(), day =>
        {
            Assert.True(day.GetProperty("lessonsPassed").GetInt32() >= 0);
            Assert.True(day.GetProperty("tasksDone").GetInt32() >= 0);
        });

        var levels = overview.GetProperty("levels");
        Assert.True(levels.GetProperty("beginner").GetInt32() + levels.GetProperty("intermediate").GetInt32() + levels.GetProperty("advanced").GetInt32() > 0);
    }

    // ---------- Students ----------

    [Fact]
    public async Task The_students_list_shows_each_student_with_track_squad_and_status()
    {
        var admin = await AdminTokenAsync();
        var students = await OkAsync(await _client.GetAsync("/api/v1/admin/students", admin));

        Assert.True(students.GetArrayLength() > 10);
        var demo = students.EnumerateArray().Single(s => s.GetProperty("fullName").GetString() == "Mohammed Yasser");
        Assert.Equal("Active", demo.GetProperty("status").GetString());
        Assert.Equal("Code Hunters", demo.GetProperty("squadName").GetString());
        Assert.All(students.EnumerateArray(), s =>
            Assert.Contains(s.GetProperty("status").GetString(), new[] { "Active", "Inactive", "Pending" }));
    }

    [Fact]
    public async Task The_admin_changes_a_students_mentor_in_one_of_their_tracks()
    {
        var studentToken = await _client.LoginWithTrackAsync(trackCode: "TESTING");
        var admin = await AdminTokenAsync();
        var id = (await OkAsync(await _client.GetAsync("/api/v1/admin/students", admin))).EnumerateArray()
            .Single(s => s.GetProperty("fullName").GetString() == "Mohammed Yasser").GetProperty("id").GetGuid();

        var detail = await OkAsync(await _client.GetAsync($"/api/v1/admin/students/{id}", admin));
        Assert.Equal(ApiFactory.DemoEmail, detail.GetProperty("email").GetString());
        var testing = detail.GetProperty("tracks").EnumerateArray().Single(t => t.GetProperty("trackCode").GetString() == "TESTING");
        var current = testing.GetProperty("mentor").GetProperty("id").GetGuid();

        var mentors = await OkAsync(await _client.GetAsync("/api/v1/admin/mentors", admin));
        var other = mentors.GetProperty("mentors").EnumerateArray()
            .First(m => m.GetProperty("trackCode").GetString() == "TESTING" && m.GetProperty("id").GetGuid() != current)
            .GetProperty("id").GetGuid();

        var changed = await OkAsync(await SendAsync(HttpMethod.Put, $"/api/v1/admin/students/{id}/mentor", admin, new { mentorId = other }));
        Assert.Equal(other, changed.GetProperty("tracks").EnumerateArray()
            .Single(t => t.GetProperty("trackCode").GetString() == "TESTING").GetProperty("mentor").GetProperty("id").GetGuid());

        // The student sees the new mentor.
        var mine = await OkAsync(await _client.GetAsync("/api/v1/student/mentor", studentToken));
        Assert.Contains(mine.GetProperty("currents").EnumerateArray(), a => a.GetProperty("mentor").GetProperty("id").GetGuid() == other);

        // A mentor of a track the student does not learn is refused.
        var gaming = mentors.GetProperty("mentors").EnumerateArray()
            .First(m => m.GetProperty("trackCode").GetString() == "GAMING").GetProperty("id").GetGuid();
        await AssertErrorAsync(await SendAsync(HttpMethod.Put, $"/api/v1/admin/students/{id}/mentor", admin, new { mentorId = gaming }),
            HttpStatusCode.Conflict, "MENTOR_NOT_IN_STUDENT_TRACKS");
        await AssertErrorAsync(await _client.GetAsync($"/api/v1/admin/students/{Guid.NewGuid()}", admin), HttpStatusCode.NotFound, "STUDENT_NOT_FOUND");
    }

    // ---------- Squads ----------

    [Fact]
    public async Task The_squads_list_shows_monitor_progress_and_seats()
    {
        var admin = await AdminTokenAsync();
        var squads = await OkAsync(await _client.GetAsync("/api/v1/admin/squads", admin));

        Assert.True(squads.GetArrayLength() > 0);
        Assert.All(squads.EnumerateArray(), s =>
        {
            Assert.InRange(s.GetProperty("progress").GetDecimal(), 0, 100);
            Assert.True(s.GetProperty("students").GetInt32() >= 0);
            Assert.Contains(s.GetProperty("status").GetString(), new[] { "Waiting", "Active", "InReview", "Completed" });
        });
        var demo = squads.EnumerateArray().Single(s => s.GetProperty("name").GetString() == "Code Hunters");
        Assert.Equal(JsonValueKind.Object, demo.GetProperty("monitor").ValueKind);
    }

    [Fact]
    public async Task The_admin_sets_a_squads_monitor()
    {
        var admin = await AdminTokenAsync();
        var squad = (await OkAsync(await _client.GetAsync("/api/v1/admin/squads", admin))).EnumerateArray().First();
        var id = squad.GetProperty("id").GetGuid();
        var mentors = (await OkAsync(await _client.GetAsync("/api/v1/admin/mentors", admin))).GetProperty("mentors").EnumerateArray().ToList();
        var current = squad.GetProperty("monitor").ValueKind == JsonValueKind.Object ? squad.GetProperty("monitor").GetProperty("id").GetGuid() : Guid.Empty;
        var next = mentors.First(m => m.GetProperty("id").GetGuid() != current && m.GetProperty("isActive").GetBoolean()).GetProperty("id").GetGuid();

        var updated = await OkAsync(await SendAsync(HttpMethod.Put, $"/api/v1/admin/squads/{id}/monitor", admin, new { mentorId = next }));

        Assert.Equal(next, updated.GetProperty("monitor").GetProperty("id").GetGuid());
        await AssertErrorAsync(await SendAsync(HttpMethod.Put, $"/api/v1/admin/squads/{id}/monitor", admin, new { mentorId = Guid.NewGuid() }),
            HttpStatusCode.NotFound, "MENTOR_NOT_FOUND");
        await AssertErrorAsync(await SendAsync(HttpMethod.Put, $"/api/v1/admin/squads/{Guid.NewGuid()}/monitor", admin, new { mentorId = next }),
            HttpStatusCode.NotFound, "SQUAD_NOT_FOUND");
    }

    // ---------- Mentors ----------

    [Fact]
    public async Task The_mentors_page_lists_mentors_with_their_stats()
    {
        var admin = await AdminTokenAsync();
        var page = await OkAsync(await _client.GetAsync("/api/v1/admin/mentors", admin));
        var mentors = page.GetProperty("mentors");
        var stats = page.GetProperty("stats");

        Assert.Equal(mentors.GetArrayLength(), stats.GetProperty("totalMentors").GetInt32());
        Assert.Equal(mentors.EnumerateArray().Count(m => m.GetProperty("isActive").GetBoolean()), stats.GetProperty("activeMentors").GetInt32());
        Assert.InRange(stats.GetProperty("averageRating").GetDecimal(), 1, 5);
        Assert.True(stats.GetProperty("upcomingSessions").GetInt32() >= 0);

        var sara = mentors.EnumerateArray().Single(m => m.GetProperty("fullName").GetString() == "Sara El-Masry");
        Assert.Equal("FRONTEND", sara.GetProperty("trackCode").GetString());
        Assert.True(sara.GetProperty("students").GetInt32() >= 0);
        Assert.True(sara.GetProperty("monitoredSquads").GetInt32() >= 0);
    }

    [Fact]
    public async Task The_admin_adds_a_mentor_who_can_then_sign_in()
    {
        var admin = await AdminTokenAsync();
        var request = new { fullName = "Mona Adel", email = "Mona.Adel@Mentors.JuniorHub.Test", password = "Mentor-pass-1!", title = "Senior QA Engineer", trackCode = "TESTING" };

        var created = await OkAsync(await SendAsync(HttpMethod.Post, "/api/v1/admin/mentors", admin, request));
        Assert.Equal("Mona Adel", created.GetProperty("fullName").GetString());
        Assert.Equal("TESTING", created.GetProperty("trackCode").GetString());
        Assert.True(created.GetProperty("isActive").GetBoolean());

        var login = await OkAsync(await _client.LoginAsync("mona.adel@mentors.juniorhub.test", "Mentor-pass-1!"));
        Assert.Equal("Mentor", login.GetProperty("role").GetString());

        await AssertErrorAsync(await SendAsync(HttpMethod.Post, "/api/v1/admin/mentors", admin, request), HttpStatusCode.Conflict, "EMAIL_TAKEN");
        await AssertErrorAsync(await SendAsync(HttpMethod.Post, "/api/v1/admin/mentors", admin, request with { email = "x@y.test", password = "short" }),
            HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await AssertErrorAsync(await SendAsync(HttpMethod.Post, "/api/v1/admin/mentors", admin, request with { email = "z@y.test", trackCode = "NOPE" }),
            HttpStatusCode.NotFound, "TRACK_NOT_FOUND");
    }

    [Fact]
    public async Task The_admin_deactivates_and_reactivates_a_mentor()
    {
        var admin = await AdminTokenAsync();
        var mentor = (await OkAsync(await _client.GetAsync("/api/v1/admin/mentors", admin))).GetProperty("mentors").EnumerateArray()
            .Single(m => m.GetProperty("fullName").GetString() == "Hassan Ali");
        var id = mentor.GetProperty("id").GetGuid();

        var off = await OkAsync(await SendAsync(HttpMethod.Patch, $"/api/v1/admin/mentors/{id}", admin, new { isActive = false }));
        Assert.False(off.GetProperty("isActive").GetBoolean());
        var detail = await OkAsync(await _client.GetAsync($"/api/v1/admin/mentors/{id}", admin));
        Assert.False(detail.GetProperty("isActive").GetBoolean());

        // An inactive mentor cannot become a monitor.
        var squad = (await OkAsync(await _client.GetAsync("/api/v1/admin/squads", admin))).EnumerateArray().First().GetProperty("id").GetGuid();
        await AssertErrorAsync(await SendAsync(HttpMethod.Put, $"/api/v1/admin/squads/{squad}/monitor", admin, new { mentorId = id }),
            HttpStatusCode.Conflict, "MENTOR_NOT_ACTIVE");

        var on = await OkAsync(await SendAsync(HttpMethod.Patch, $"/api/v1/admin/mentors/{id}", admin, new { isActive = true }));
        Assert.True(on.GetProperty("isActive").GetBoolean());
    }

    // ---------- Tracks ----------

    [Fact]
    public async Task The_tracks_page_lists_every_track_with_its_stats()
    {
        var admin = await AdminTokenAsync();
        var page = await OkAsync(await _client.GetAsync("/api/v1/admin/tracks", admin));
        var tracks = page.GetProperty("tracks");
        var stats = page.GetProperty("stats");

        Assert.Equal(8, tracks.GetArrayLength());
        Assert.Equal(8, stats.GetProperty("totalTracks").GetInt32());
        Assert.True(stats.GetProperty("activeSprints").GetInt32() >= 0);
        Assert.InRange(stats.GetProperty("averageCompletion").GetDecimal(), 0, 100);

        var top = tracks.EnumerateArray().OrderByDescending(t => t.GetProperty("students").GetInt32()).First();
        Assert.Equal(top.GetProperty("name").GetString(), stats.GetProperty("topTrack").GetString());
        Assert.All(tracks.EnumerateArray(), t =>
        {
            Assert.InRange(t.GetProperty("progress").GetDecimal(), 0, 100);
            Assert.True(t.GetProperty("squads").GetInt32() >= 0);
        });
    }

    [Fact]
    public async Task Changing_a_roles_permissions_keeps_its_description()
    {
        var token = await AdminTokenAsync();
        var roles = (await (await _client.GetAsync("/api/v1/admin/roles", token)).JsonAsync()).EnumerateArray().ToList();
        var role = roles.First(r => r.GetProperty("name").GetString() != "System Admin");
        var id = role.GetProperty("id").GetGuid();
        var meta = role.GetProperty("meta").GetString();

        var permissions = role.GetProperty("permissions").EnumerateArray()
            .Select(p => new { area = p.GetProperty("area").GetString(), canView = true, canEdit = true, canDelete = false }).ToList();
        var saved = await SendAsync(HttpMethod.Put, $"/api/v1/admin/roles/{id}", token,
            new { name = role.GetProperty("name").GetString(), permissions });
        Assert.True(saved.IsSuccessStatusCode, await saved.Content.ReadAsStringAsync());

        var after = (await (await _client.GetAsync("/api/v1/admin/roles", token)).JsonAsync()).EnumerateArray()
            .Single(r => r.GetProperty("id").GetGuid() == id);
        Assert.Equal(meta, after.GetProperty("meta").GetString());
        Assert.All(after.GetProperty("permissions").EnumerateArray(), p => Assert.True(p.GetProperty("canEdit").GetBoolean()));
    }
}
