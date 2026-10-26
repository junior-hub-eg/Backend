using System.Net;
using System.Text.Json;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using JuniorHub.Tests.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Tests.Api;

/// <summary>Report trends and Excel exports for the admin, the monitor and the teacher.</summary>
public sealed class ReportTrendsExportApiTests
{
    private const string Xlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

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

    /// <summary>The shape every trends endpoint answers with.</summary>
    private static void AssertTrends(JsonElement trends, string[] metrics, int weeks)
    {
        Assert.Equal("Week", trends.GetProperty("bucket").GetString());
        var from = DateOnly.Parse(trends.GetProperty("from").GetString()!);
        var to = DateOnly.Parse(trends.GetProperty("to").GetString()!);
        Assert.True(from <= to);
        var series = trends.GetProperty("series").EnumerateArray().ToList();
        Assert.Equal(weeks, series.Count);
        Assert.Equal(from, DateOnly.Parse(series[0].GetProperty("start").GetString()!));
        foreach (var point in series)
            Assert.Equal(metrics.Order(), point.GetProperty("values").EnumerateObject().Select(p => p.Name).Order());
        foreach (var total in new[] { "current", "previous" })
        {
            var values = trends.GetProperty(total);
            Assert.Equal(metrics.Order(), values.EnumerateObject().Select(p => p.Name).Order());
            Assert.All(values.EnumerateObject(), v => Assert.True(v.Value.GetDecimal() >= 0));
        }
    }

    private static async Task<IReadOnlyList<string>> AssertWorkbookAsync(HttpResponseMessage response, string filePrefix)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        Assert.Equal(Xlsx, response.Content.Headers.ContentType?.MediaType);
        var name = response.Content.Headers.ContentDisposition?.FileNameStar ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"');
        Assert.Matches($"^{filePrefix}-\\d{{4}}-\\d{{2}}-\\d{{2}}\\.xlsx$", name);
        return XlsxWriterTests.SheetNames(await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Admin_trends_and_export()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        string[] metrics = ["activeStudents", "newStudents", "lessonsPassed", "tasksDone", "submissions", "sessionsCompleted", "xpAwarded"];

        var trends = await OkAsync(await client.GetAsync("/api/v1/admin/reports/trends", admin));
        AssertTrends(trends, metrics, 12);
        var weekly = trends.GetProperty("series").EnumerateArray().Sum(p => p.GetProperty("values").GetProperty("lessonsPassed").GetDecimal());
        Assert.Equal(trends.GetProperty("current").GetProperty("lessonsPassed").GetDecimal(), weekly);

        var ranged = await OkAsync(await client.GetAsync("/api/v1/admin/reports/trends?from=2026-09-01&to=2026-09-20&trackCode=testing", admin));
        AssertTrends(ranged, metrics, 3);
        Assert.Equal("2026-09-20", ranged.GetProperty("to").GetString());

        await AssertErrorAsync(await client.GetAsync("/api/v1/admin/reports/trends?from=2026-10-01&to=2026-09-01", admin), HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await AssertErrorAsync(await client.GetAsync("/api/v1/admin/reports/trends?from=2025-01-01&to=2026-10-01", admin), HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await AssertErrorAsync(await client.GetAsync("/api/v1/admin/reports/trends?trackCode=NOPE", admin), HttpStatusCode.BadRequest, "VALIDATION_FAILED");

        var sheets = await AssertWorkbookAsync(await client.GetAsync("/api/v1/admin/reports/export", admin), "junior-hub-report");
        Assert.Equal(["Summary", "Trends", "Tracks", "Squads", "Mentors", "System"], sheets);
        var arabic = await AssertWorkbookAsync(await client.GetAsync("/api/v1/admin/reports/export?lang=ar&trackCode=TESTING", admin), "junior-hub-report");
        Assert.Equal(["الملخص", "الاتجاهات", "المسارات", "الفرق", "المرشدون", "النظام"], arabic);
        await AssertErrorAsync(await client.GetAsync("/api/v1/admin/reports/export?lang=fr", admin), HttpStatusCode.BadRequest, "VALIDATION_FAILED");

        var student = await client.LoginWithTrackAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/admin/reports/trends", student)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/admin/reports/export", student)).StatusCode);
    }

    [Fact]
    public async Task Monitor_trends_and_export_for_their_squads_only()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        Guid mine, other;
        string email;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            var squad = await db.Squads.Where(s => s.MonitorId != null).OrderBy(s => s.Name).FirstAsync();
            mine = squad.Id;
            other = await db.Squads.Where(s => s.MonitorId != null && s.MonitorId != squad.MonitorId).Select(s => s.Id).FirstAsync();
            email = await db.Users.Where(u => u.Id == squad.MonitorId).Select(u => u.Email).SingleAsync();
        }
        var token = await client.LoginForTokenAsync(email);
        string[] metrics = ["tasksDone", "storyPoints", "activeMembers", "reviews", "sessionsCompleted", "chatMessages"];

        AssertTrends(await OkAsync(await client.GetAsync("/api/v1/monitor/reports/trends", token)), metrics, 12);
        AssertTrends(await OkAsync(await client.GetAsync($"/api/v1/monitor/reports/trends?squadId={mine}&from=2026-08-01&to=2026-10-26", token)), metrics, 13);
        await AssertErrorAsync(await client.GetAsync($"/api/v1/monitor/reports/trends?squadId={other}", token), HttpStatusCode.Forbidden, "NOT_YOUR_SQUAD");
        await AssertErrorAsync(await client.GetAsync($"/api/v1/monitor/reports/export?squadId={other}", token), HttpStatusCode.Forbidden, "NOT_YOUR_SQUAD");
        await AssertErrorAsync(await client.GetAsync("/api/v1/monitor/reports/trends?from=2026-10-26&to=2026-01-01", token), HttpStatusCode.BadRequest, "VALIDATION_FAILED");

        var sheets = await AssertWorkbookAsync(await client.GetAsync($"/api/v1/monitor/reports/export?squadId={mine}", token), "junior-hub-squad-report");
        Assert.Equal(["Summary", "Trends", "Members", "Sprints"], sheets);
        var arabic = await AssertWorkbookAsync(await client.GetAsync("/api/v1/monitor/reports/export?lang=ar", token), "junior-hub-squad-report");
        Assert.Equal(["الملخص", "الاتجاهات", "الأعضاء", "السباقات"], arabic);

        var admin = await client.AdminTokenAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/monitor/reports/trends", admin)).StatusCode);
    }

    [Fact]
    public async Task Teacher_trends_and_export_for_their_classes_only()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        using (var fill = factory.Services.CreateScope())
            await new TeacherWorkspaceSeed(fill.ServiceProvider.GetRequiredService<JuniorHubDbContext>(), TimeProvider.System).FillAsync(CancellationToken.None);
        var nour = await client.LoginForTokenAsync(TeacherWorkspaceSeed.TeacherEmail);
        string[] metrics = ["activeStudents", "lessonsPassed", "assignmentsSubmitted", "averageScore"];

        var classes = (await OkAsync(await client.GetAsync("/api/v1/teacher/classes", nour))).EnumerateArray().Select(c => c.GetProperty("id").GetGuid()).ToList();
        Assert.NotEmpty(classes);
        Guid notMine;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            notMine = await db.SchoolClasses.Where(c => !classes.Contains(c.Id)).Select(c => c.Id).FirstOrDefaultAsync();
            if (notMine == Guid.Empty) notMine = Guid.NewGuid();
        }

        var all = await OkAsync(await client.GetAsync("/api/v1/teacher/progress/trends", nour));
        AssertTrends(all, metrics, 12);
        Assert.InRange(all.GetProperty("current").GetProperty("averageScore").GetDecimal(), 0, 100);
        AssertTrends(await OkAsync(await client.GetAsync($"/api/v1/teacher/progress/trends?classId={classes[0]}&from=2026-10-01&to=2026-10-26", nour)), metrics, 4);
        await AssertErrorAsync(await client.GetAsync($"/api/v1/teacher/progress/trends?classId={notMine}", nour), HttpStatusCode.Forbidden, "NOT_YOUR_CLASS");
        await AssertErrorAsync(await client.GetAsync($"/api/v1/teacher/progress/export?classId={notMine}", nour), HttpStatusCode.Forbidden, "NOT_YOUR_CLASS");

        var sheets = await AssertWorkbookAsync(await client.GetAsync($"/api/v1/teacher/progress/export?classId={classes[0]}", nour), "junior-hub-class-report");
        Assert.Equal(["Summary", "Trends", "Students", "Assignments"], sheets);
        var arabic = await AssertWorkbookAsync(await client.GetAsync("/api/v1/teacher/progress/export?lang=ar", nour), "junior-hub-class-report");
        Assert.Equal(["الملخص", "الاتجاهات", "الطلاب", "الواجبات"], arabic);

        var student = await client.LoginWithTrackAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/teacher/progress/trends", student)).StatusCode);
    }
}
