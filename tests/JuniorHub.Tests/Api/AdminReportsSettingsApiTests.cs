using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace JuniorHub.Tests.Api;

/// <summary>
/// Admin Reports &amp; Analytics and System Settings (23 Oct 2026). Settings take effect: maintenance mode closes the site for
/// everyone but the admin, closing registration stops student sign-up, and turning off notifications stops the admin's
/// notification emails.
/// </summary>
public sealed class AdminReportsSettingsApiTests
{
    private static async Task<string> AdminAsync(HttpClient client)
    {
        var login = await OkAsync(await client.PostAsJsonAsync("/api/v1/auth/admin/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword }));
        return login.GetProperty("accessToken").GetString()!;
    }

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

    private static object Settings(
        bool maintenance = false, bool registration = true, bool notifications = true, string name = "Junior Hub", string email = "support@junior-hub.com") => new
    {
        platformName = name,
        supportEmail = email,
        timeZone = "(UTC+02:00) Cairo",
        maintenanceMode = maintenance,
        allowStudentRegistration = registration,
        emailNotifications = notifications,
    };

    // ---------- Reports ----------

    [Theory]
    [InlineData("week")]
    [InlineData("month")]
    [InlineData("year")]
    public async Task The_report_has_stats_a_performance_series_and_levels_for_the_period(string period)
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await AdminAsync(client);

        var report = await OkAsync(await client.GetAsync($"/api/v1/admin/reports?period={period}", admin));

        Assert.Equal(period, report.GetProperty("period").GetString(), ignoreCase: true);
        var stats = report.GetProperty("stats");
        Assert.InRange(stats.GetProperty("completionRate").GetDecimal(), 0, 100);
        Assert.InRange(stats.GetProperty("activeEngagement").GetDecimal(), 0, 100);
        Assert.InRange(stats.GetProperty("averageScore").GetDecimal(), 0, 100);
        Assert.True(stats.GetProperty("certificatesIssued").GetInt32() >= 0);

        var series = report.GetProperty("performance");
        Assert.Equal(7, series.GetArrayLength());
        Assert.All(series.EnumerateArray(), p =>
        {
            Assert.True(p.GetProperty("lessonsPassed").GetInt32() >= 0);
            Assert.True(p.GetProperty("tasksDone").GetInt32() >= 0);
            Assert.False(string.IsNullOrEmpty(p.GetProperty("from").GetString()));
        });

        var levels = report.GetProperty("levels");
        Assert.True(levels.GetProperty("beginner").GetInt32() + levels.GetProperty("intermediate").GetInt32() + levels.GetProperty("advanced").GetInt32() > 0);
    }

    [Fact]
    public async Task A_longer_period_counts_at_least_as_much_activity()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await AdminAsync(client);

        var week = await OkAsync(await client.GetAsync("/api/v1/admin/reports?period=week", admin));
        var year = await OkAsync(await client.GetAsync("/api/v1/admin/reports?period=year", admin));

        int Sum(JsonElement r) => r.GetProperty("performance").EnumerateArray().Sum(p => p.GetProperty("lessonsPassed").GetInt32() + p.GetProperty("tasksDone").GetInt32());
        Assert.True(Sum(year) >= Sum(week));
        await AssertErrorAsync(await client.GetAsync("/api/v1/admin/reports?period=decade", admin), HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    // ---------- Settings ----------

    [Fact]
    public async Task The_admin_reads_and_saves_the_settings()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await AdminAsync(client);

        var defaults = await OkAsync(await client.GetAsync("/api/v1/admin/settings", admin));
        Assert.Equal("Junior Hub", defaults.GetProperty("platformName").GetString());
        Assert.False(defaults.GetProperty("maintenanceMode").GetBoolean());
        Assert.True(defaults.GetProperty("allowStudentRegistration").GetBoolean());
        Assert.True(defaults.GetProperty("emailNotifications").GetBoolean());

        var saved = await OkAsync(await TracksApiTests.SendAsync(client, HttpMethod.Put, "/api/v1/admin/settings", admin,
            Settings(name: "Junior Hub Egypt", email: "help@junior-hub.com")));
        Assert.Equal("Junior Hub Egypt", saved.GetProperty("platformName").GetString());
        Assert.Equal("Junior Hub Egypt", (await OkAsync(await client.GetAsync("/api/v1/admin/settings", admin))).GetProperty("platformName").GetString());

        // Everyone can read the public part, without signing in.
        var status = await OkAsync(await client.GetAsync("/api/v1/platform/status"));
        Assert.Equal("Junior Hub Egypt", status.GetProperty("platformName").GetString());
        Assert.Equal("help@junior-hub.com", status.GetProperty("supportEmail").GetString());
        Assert.False(status.GetProperty("maintenanceMode").GetBoolean());
        Assert.True(status.GetProperty("studentRegistrationOpen").GetBoolean());

        await AssertErrorAsync(await TracksApiTests.SendAsync(client, HttpMethod.Put, "/api/v1/admin/settings", admin, Settings(name: "", email: "not-an-email")),
            HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        var student = await client.LoginForTokenAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/admin/settings", student)).StatusCode);
    }

    [Fact]
    public async Task Maintenance_mode_closes_the_site_for_everyone_but_the_admin()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await AdminAsync(client);
        var student = await client.LoginWithTrackAsync();

        await OkAsync(await TracksApiTests.SendAsync(client, HttpMethod.Put, "/api/v1/admin/settings", admin, Settings(maintenance: true)));

        await AssertErrorAsync(await client.GetAsync("/api/v1/hub", student), HttpStatusCode.ServiceUnavailable, "MAINTENANCE");
        await AssertErrorAsync(await client.LoginAsync(ApiFactory.DemoEmail, ApiFactory.Password), HttpStatusCode.ServiceUnavailable, "MAINTENANCE");
        Assert.True((await OkAsync(await client.GetAsync("/api/v1/platform/status"))).GetProperty("maintenanceMode").GetBoolean());

        // The admin still signs in and works, and can turn it off.
        var adminAgain = await AdminAsync(client);
        await OkAsync(await client.GetAsync("/api/v1/admin/overview", adminAgain));
        await OkAsync(await TracksApiTests.SendAsync(client, HttpMethod.Put, "/api/v1/admin/settings", adminAgain, Settings(maintenance: false)));

        await OkAsync(await client.GetAsync("/api/v1/hub", student));
    }

    [Fact]
    public async Task Closing_registration_stops_student_sign_up_only()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await AdminAsync(client);
        await OkAsync(await TracksApiTests.SendAsync(client, HttpMethod.Put, "/api/v1/admin/settings", admin, Settings(registration: false)));

        await AssertErrorAsync(await client.PostAsJsonAsync("/api/v1/auth/register",
                new { fullName = "Late Student", phone = "01012345678", email = "late@example.com", password = "Signup-pass-1!", gender = "Male" }),
            HttpStatusCode.Forbidden, "REGISTRATION_CLOSED");

        // A monitor can still sign up (the admin approves them anyway).
        await OkAsync(await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            role = "Mentor", fullName = "Late Monitor", phone = "01012345678", email = "late.monitor@example.com", password = "Signup-pass-1!",
            gender = "Female", trackCode = "TESTING", title = "QA Lead", yearsOfExperience = 4,
        }));
        Assert.False((await OkAsync(await client.GetAsync("/api/v1/platform/status"))).GetProperty("studentRegistrationOpen").GetBoolean());
    }

    [Fact]
    public async Task Turning_off_notifications_stops_the_approval_emails()
    {
        var emails = new RecordingEmailSender();
        await using var factory = new RecordingEmailApiFactory(emails);
        var client = factory.CreateApiClient();
        var admin = await AdminAsync(client);
        await OkAsync(await TracksApiTests.SendAsync(client, HttpMethod.Put, "/api/v1/admin/settings", admin, Settings(notifications: false)));

        const string email = "quiet.monitor@example.com";
        await OkAsync(await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            role = "Mentor", fullName = "Quiet Monitor", phone = "01012345678", email, password = "Signup-pass-1!",
            gender = "Female", trackCode = "TESTING", title = "QA Lead", yearsOfExperience = 4,
        }));
        await OkAsync(await client.PostAsJsonAsync("/api/v1/auth/register/confirm", new { email, code = ApiFactory.DemoCode }));
        var id = (await OkAsync(await client.GetAsync("/api/v1/admin/approvals", admin))).EnumerateArray()
            .Single(a => a.GetProperty("email").GetString() == email).GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.NoContent, (await TracksApiTests.SendAsync(client, HttpMethod.Post, $"/api/v1/admin/approvals/{id}/approve", admin)).StatusCode);

        // The sign-up code was sent (codes always are); the approval email was not.
        Assert.Contains(emails.Sent, m => m.To == email && m.Subject.Contains("verification", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(emails.Sent, m => m.To == email && m.Subject.Contains("ready", StringComparison.OrdinalIgnoreCase));
    }
}
