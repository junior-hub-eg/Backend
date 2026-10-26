using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Reports;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Platform;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Tests.Api;

/// <summary>Scheduled report emails for admins, mentors and teachers (26 Oct 2026).</summary>
public sealed class ReportScheduleApiTests
{
    private const string Path = "/api/v1/me/report-schedule";
    private const string MentorEmail = "sara.elmasry@mentors.juniorhub.demo";

    private sealed class FixedClock(DateTime nowUtc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(nowUtc);
    }

    private static (RecordingEmailSender Emails, RecordingEmailApiFactory Factory, HttpClient Client) Create()
    {
        var emails = new RecordingEmailSender();
        var factory = new RecordingEmailApiFactory(emails);
        return (emails, factory, factory.CreateApiClient());
    }

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return response.StatusCode == HttpStatusCode.NoContent ? default : await response.JsonAsync();
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string token, object? body = null) =>
        TracksApiTests.SendAsync(client, method, path, token, body);

    /// <summary>The number on the email line that starts with the label.</summary>
    private static decimal Value(string body, string label)
    {
        var match = Regex.Match(body, $"^- {Regex.Escape(label)}: ([0-9.]+)", RegexOptions.Multiline);
        Assert.True(match.Success, $"No line for {label} in:\n{body}");
        return decimal.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
    }

    [Fact]
    public async Task Students_cannot_use_report_emails()
    {
        var (_, factory, client) = Create();
        await using var _ = factory;
        var student = await client.LoginWithTrackAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Path, student)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Put, Path, student,
            new { enabled = true, frequency = "Weekly", dayOfWeek = 0, dayOfMonth = 1, language = "en" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Post, $"{Path}/send-now", student)).StatusCode);
    }

    [Fact]
    public async Task The_schedule_has_defaults_is_saved_and_validated()
    {
        var (_, factory, client) = Create();
        await using var _ = factory;
        var admin = await client.AdminTokenAsync();

        var defaults = await OkAsync(await client.GetAsync(Path, admin));
        Assert.False(defaults.GetProperty("enabled").GetBoolean());
        Assert.Equal("Weekly", defaults.GetProperty("frequency").GetString());
        Assert.Equal(0, defaults.GetProperty("dayOfWeek").GetInt32());
        Assert.Equal(1, defaults.GetProperty("dayOfMonth").GetInt32());
        Assert.Equal("en", defaults.GetProperty("language").GetString());
        Assert.Equal(ApiFactory.AdminEmail, defaults.GetProperty("email").GetString());
        Assert.Equal(JsonValueKind.Null, defaults.GetProperty("lastSentUtc").ValueKind);
        Assert.Equal(JsonValueKind.Null, defaults.GetProperty("nextSendUtc").ValueKind);

        // The site language (Arabic in the browser) is the default language.
        var request = new HttpRequestMessage(HttpMethod.Get, Path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", admin);
        request.Headers.AcceptLanguage.ParseAdd("ar");
        Assert.Equal("ar", (await OkAsync(await client.SendAsync(request))).GetProperty("language").GetString());

        var saved = await OkAsync(await SendAsync(client, HttpMethod.Put, Path, admin,
            new { enabled = true, frequency = "Weekly", dayOfWeek = 2, dayOfMonth = 15, language = "ar" }));
        Assert.True(saved.GetProperty("enabled").GetBoolean());
        Assert.Equal(2, saved.GetProperty("dayOfWeek").GetInt32());
        Assert.Equal(15, saved.GetProperty("dayOfMonth").GetInt32());
        Assert.Equal("ar", saved.GetProperty("language").GetString());
        var next = saved.GetProperty("nextSendUtc").GetDateTime().ToUniversalTime();
        Assert.True(next > DateTime.UtcNow && next <= DateTime.UtcNow.AddDays(7));
        var (day, time) = SchoolCalendar.FromUtc(next);
        Assert.Equal(DayOfWeek.Tuesday, day.DayOfWeek);
        Assert.Equal(new TimeOnly(8, 0), time);
        Assert.Equal(saved.GetRawText(), (await OkAsync(await client.GetAsync(Path, admin))).GetRawText());

        var monthly = await OkAsync(await SendAsync(client, HttpMethod.Put, Path, admin, new { enabled = true, frequency = "Monthly", dayOfMonth = 28 }));
        Assert.Equal("Monthly", monthly.GetProperty("frequency").GetString());
        Assert.Equal(2, monthly.GetProperty("dayOfWeek").GetInt32());
        Assert.Equal(28, SchoolCalendar.FromUtc(monthly.GetProperty("nextSendUtc").GetDateTime().ToUniversalTime()).Day.Day);

        var invalid = await SendAsync(client, HttpMethod.Put, Path, admin,
            new { enabled = true, frequency = "Daily", dayOfWeek = 7, dayOfMonth = 29, language = "fr" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var errors = (await invalid.JsonAsync()).GetProperty("errors");
        foreach (var field in new[] { "frequency", "dayOfWeek", "dayOfMonth", "language" })
            Assert.True(errors.TryGetProperty(field, out var _ignored), $"No error for {field}: {errors}");
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Put, Path, admin, new { frequency = "Weekly" })).StatusCode);

        var off = await OkAsync(await SendAsync(client, HttpMethod.Put, Path, admin, new { enabled = false, frequency = "Weekly" }));
        Assert.Equal(JsonValueKind.Null, off.GetProperty("nextSendUtc").ValueKind);
    }

    [Fact]
    public async Task Send_now_emails_the_admin_report_once_every_ten_minutes()
    {
        var (emails, factory, client) = Create();
        await using var _ = factory;
        var admin = await client.AdminTokenAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Post, $"{Path}/send-now", admin)).StatusCode);
        var email = Assert.Single(emails.Sent);
        Assert.Equal(ApiFactory.AdminEmail, email.To);
        Assert.StartsWith("Junior Hub · Weekly report · ", email.Subject);
        Assert.Contains("https://junior-hub-admin.vercel.app/admin/reports", email.Body);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            var now = DateTime.UtcNow;
            var from = now.AddDays(-7);
            var previous = now.AddDays(-14);
            Assert.Equal(await db.LessonProgress.CountAsync(l => l.CompletedUtc >= from && l.CompletedUtc < now), Value(email.Body, "Lessons passed"));
            Assert.Equal(await db.ActivityEvents.Where(e => e.CreatedUtc >= from && e.CreatedUtc < now).Select(e => e.StudentId).Distinct().CountAsync(),
                Value(email.Body, "Active students"));
            var previousActive = await db.ActivityEvents.Where(e => e.CreatedUtc >= previous && e.CreatedUtc < from).Select(e => e.StudentId)
                .Distinct().CountAsync();
            Assert.Contains($"- Active students: {Value(email.Body, "Active students")} (previous {previousActive}, ", email.Body);
            Assert.Equal(await db.SquadTasks.CountAsync(t => t.Status == SquadTaskStatus.Done && t.CompletedUtc >= from && t.CompletedUtc < now),
                Value(email.Body, "Squad tasks done"));
            foreach (var label in new[] { "New students", "Project submissions", "Mentor sessions completed", "Pending requests", "Certificates issued" })
                Value(email.Body, label);
        }

        var again = await SendAsync(client, HttpMethod.Post, $"{Path}/send-now", admin);
        Assert.Equal(HttpStatusCode.TooManyRequests, again.StatusCode);
        Assert.Equal("REPORT_SENT_RECENTLY", (await again.JsonAsync()).GetProperty("code").GetString());
        Assert.Single(emails.Sent);

        var schedule = await OkAsync(await client.GetAsync(Path, admin));
        Assert.NotEqual(JsonValueKind.Null, schedule.GetProperty("lastSentUtc").ValueKind);
        Assert.False(schedule.GetProperty("enabled").GetBoolean());
    }

    [Fact]
    public async Task The_mentor_gets_their_squads_report_in_Arabic()
    {
        var (emails, factory, client) = Create();
        await using var _ = factory;
        var mentor = await client.LoginForTokenAsync(MentorEmail);
        await OkAsync(await SendAsync(client, HttpMethod.Put, Path, mentor, new { enabled = true, frequency = "Weekly", dayOfWeek = 0, language = "ar" }));

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Post, $"{Path}/send-now", mentor)).StatusCode);
        var email = Assert.Single(emails.Sent);
        Assert.Equal(MentorEmail, email.To);
        Assert.StartsWith("جونيور هب · التقرير الأسبوعي · ", email.Subject);
        Assert.Contains("https://junor-hub-front.vercel.app/mentor/reports", email.Body);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var mentorId = await db.Users.Where(u => u.Email == MentorEmail).Select(u => u.Id).SingleAsync();
        var now = DateTime.UtcNow;
        var from = now.AddDays(-7);
        var squads = await db.Squads.Where(s => s.MonitorId == mentorId).Select(s => s.Id).ToListAsync();
        var done = await db.SquadTasks.Where(t => t.Status == SquadTaskStatus.Done && t.CompletedUtc >= from && t.CompletedUtc < now
            && db.Sprints.Any(s => s.Id == t.SprintId && squads.Contains(s.SquadId))).ToListAsync();
        Assert.Equal(done.Count, Value(email.Body, "المهام المنجزة في فرقك"));
        Assert.Equal(done.Sum(t => t.StoryPoints), Value(email.Body, "نقاط القصص المنجزة"));
        Assert.Equal(await db.Squads.CountAsync(s => s.MonitorId == mentorId && s.ProjectStatus == ProjectStatus.InReview),
            Value(email.Body, "مراجعات في الانتظار"));
        Assert.Equal(await db.MentorSessions.CountAsync(s => s.MentorId == mentorId && s.CancelledUtc == null && s.StartsUtc >= now
            && s.StartsUtc < now.AddDays(7)), Value(email.Body, "الجلسات القادمة (خلال 7 أيام)"));
        Value(email.Body, "أعضاء الفرق النشطون");
        Value(email.Body, "طلاب بلا نشاط منذ 7 أيام أو أكثر");
    }

    [Fact]
    public async Task The_teacher_gets_their_classes_monthly_report()
    {
        var (emails, factory, client) = Create();
        await using var _ = factory;
        using (var fill = factory.Services.CreateScope())
            await new TeacherWorkspaceSeed(fill.ServiceProvider.GetRequiredService<JuniorHubDbContext>(), TimeProvider.System).FillAsync(CancellationToken.None);
        var teacher = await client.LoginForTokenAsync(TeacherWorkspaceSeed.TeacherEmail);
        await OkAsync(await SendAsync(client, HttpMethod.Put, Path, teacher, new { enabled = true, frequency = "Monthly", dayOfMonth = 1, language = "en" }));

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Post, $"{Path}/send-now", teacher)).StatusCode);
        var email = Assert.Single(emails.Sent);
        Assert.Equal(TeacherWorkspaceSeed.TeacherEmail, email.To);
        Assert.StartsWith("Junior Hub · Monthly report · ", email.Subject);
        Assert.Contains("https://junor-hub-front.vercel.app/teacher/progress", email.Body);
        Assert.True(Value(email.Body, "Active students in your classes") > 0);
        foreach (var label in new[] { "Lessons passed", "Assignments submitted", "Waiting for a grade" })
            Value(email.Body, label);
        Assert.Contains("- Average score: ", email.Body);
    }

    [Fact]
    public async Task Due_reports_are_sent_once_per_period_and_only_when_on()
    {
        var (emails, factory, _) = Create();
        await using var __ = factory;
        var now = DateTime.UtcNow;
        Guid adminId, mentorId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            adminId = await db.Users.Where(u => u.Email == ApiFactory.AdminEmail).Select(u => u.Id).SingleAsync();
            mentorId = await db.Users.Where(u => u.Email == MentorEmail).Select(u => u.Id).SingleAsync();
            var studentId = await db.Users.Where(u => u.Email == ApiFactory.DemoEmail).Select(u => u.Id).SingleAsync();
            var today = SchoolCalendar.FromUtc(now).Day;
            var savedLongAgo = now.AddDays(-30);

            var on = new ReportSchedule(adminId, "en", savedLongAgo);
            on.Change(true, ReportFrequency.Weekly, (int)today.DayOfWeek, 1, "en", savedLongAgo);
            var off = new ReportSchedule(mentorId, "en", savedLongAgo);
            off.Change(false, ReportFrequency.Weekly, (int)today.DayOfWeek, 1, "en", savedLongAgo);
            var student = new ReportSchedule(studentId, "en", savedLongAgo);
            student.Change(true, ReportFrequency.Weekly, (int)today.DayOfWeek, 1, "en", savedLongAgo);
            db.ReportSchedules.AddRange(on, off, student);
            await db.SaveChangesAsync();
        }

        async Task<int> RunAsync(DateTime at)
        {
            using var scope = factory.Services.CreateScope();
            var sp = scope.ServiceProvider;
            var sender = new DueReportSender(sp.GetRequiredService<IReportScheduleRepository>(), sp.GetRequiredService<JuniorHub.Application.Abstractions.IUnitOfWork>(),
                sp.GetRequiredService<ReportMailer>(), new FixedClock(at));
            var errors = new List<Exception>();
            var sent = await sender.SendDueAsync((_, e) => errors.Add(e), CancellationToken.None);
            Assert.Empty(errors);
            return sent;
        }

        // A day after this week's time: the admin's report goes out once, the mentor's (off) and the student's never.
        var tomorrow = now.AddDays(1);
        Assert.Equal(1, await RunAsync(tomorrow));
        Assert.Equal(0, await RunAsync(tomorrow.AddMinutes(15)));
        Assert.Equal(0, await RunAsync(tomorrow.AddDays(5)));
        var email = Assert.Single(emails.Sent);
        Assert.Equal(ApiFactory.AdminEmail, email.To);

        // The next week it goes out again.
        Assert.Equal(1, await RunAsync(tomorrow.AddDays(7)));
        Assert.Equal(2, emails.Sent.Count);
        Assert.All(emails.Sent, e => Assert.Equal(ApiFactory.AdminEmail, e.To));
    }
}
