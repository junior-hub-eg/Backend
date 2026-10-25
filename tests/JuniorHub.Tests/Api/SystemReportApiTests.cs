using System.Net;

namespace JuniorHub.Tests.Api;

/// <summary>Review notes of 25 Oct 2026: a report with every detail of the system.</summary>
public sealed class SystemReportApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateApiClient();

    [Fact]
    public async Task The_report_counts_every_part_of_the_system()
    {
        var admin = await _client.AdminTokenAsync();
        var response = await _client.GetAsync("/api/v1/admin/reports/system", admin);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var report = await response.JsonAsync();

        var users = report.GetProperty("users");
        Assert.Equal(users.GetProperty("total").GetInt32(), users.GetProperty("byRole").EnumerateArray().Sum(r => r.GetProperty("count").GetInt32()));
        Assert.Contains(users.GetProperty("byRole").EnumerateArray(), r => r.GetProperty("key").GetString() == "Student");
        Assert.True(report.GetProperty("students").GetProperty("total").GetInt32() > 0);
        Assert.NotEmpty(report.GetProperty("students").GetProperty("byTrack").EnumerateArray());
        Assert.True(report.GetProperty("learning").GetProperty("tracks").GetInt32() > 0);
        Assert.True(report.GetProperty("mentorship").GetProperty("mentors").GetInt32() > 0);
        Assert.True(report.GetProperty("squads").GetProperty("total").GetInt32() > 0);
        Assert.True(report.GetProperty("teaching").TryGetProperty("classes", out _));
        Assert.True(report.GetProperty("recruitment").TryGetProperty("applications", out _));
        Assert.True(report.GetProperty("platform").TryGetProperty("announcements", out _));

        var student = await _client.LoginWithTrackAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/v1/admin/reports/system", student)).StatusCode);
    }

    [Fact]
    public async Task The_live_feed_lists_the_newest_student_events_first()
    {
        var admin = await _client.AdminTokenAsync();
        var feed = await (await _client.GetAsync("/api/v1/admin/activity?limit=5", admin)).JsonAsync();
        var items = feed.EnumerateArray().ToList();
        Assert.InRange(items.Count, 1, 5);
        Assert.All(items, i => Assert.False(string.IsNullOrEmpty(i.GetProperty("studentName").GetString())));
        var times = items.Select(i => i.GetProperty("createdUtc").GetDateTime()).ToList();
        Assert.Equal(times.OrderByDescending(x => x), times);

        var student = await _client.LoginWithTrackAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/v1/admin/activity", student)).StatusCode);
    }
}
