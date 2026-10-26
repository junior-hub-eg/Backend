using System.Net;
using System.Text.Json;
using JuniorHub.Application.Common;
using JuniorHub.Application.MentorArea;
using JuniorHub.Domain.Enums;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>The mentor area, phase 2 (design M5–M9, 26 Oct 2026): students, calendar, announcements, reports and settings.</summary>
public sealed class MentorAreaPhase2ApiTests
{
    private static readonly Guid DataWizards = SeedIds.For("squad", "squad-53");

    private static async Task<(Guid MentorId, string Email, string Token)> MonitorOfAsync(ApiFactory factory, HttpClient client, Guid squadId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var monitor = await db.Squads.Where(s => s.Id == squadId).Select(s => s.MonitorId!.Value).SingleAsync();
        var email = await db.Users.Where(u => u.Id == monitor).Select(u => u.Email).SingleAsync();
        return (monitor, email, await client.LoginForTokenAsync(email));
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

    [Fact]
    public async Task My_students_and_a_student_page_with_a_shared_note_and_another_mentor_is_refused()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var (mentorId, _, token) = await MonitorOfAsync(factory, client, DataWizards);

        var mine = await OkAsync(await client.GetAsync("/api/v1/monitor/my-students", token));
        var rows = mine.GetProperty("squadStudents").EnumerateArray().ToList();
        var row = rows.First(r => r.GetProperty("squadId").GetGuid() == DataWizards);
        var student = row.GetProperty("studentId").GetGuid();
        Assert.Equal("Intermediate", row.GetProperty("level").GetString());

        var page = await OkAsync(await client.GetAsync($"/api/v1/monitor/my-students/{student}", token));
        Assert.Equal(DataWizards, page.GetProperty("currentSquad").GetProperty("squadId").GetGuid());
        Assert.True(page.GetProperty("squads").GetArrayLength() >= 1);

        var note = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/my-students/{student}/notes", token,
            new { text = "Great progress on the dashboard.", share = true }));
        Assert.True(note.GetProperty("shared").GetBoolean());
        var again = await OkAsync(await client.GetAsync($"/api/v1/monitor/my-students/{student}", token));
        Assert.Single(again.GetProperty("notes").EnumerateArray());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var stranger = await db.Students.Where(s => !db.SquadMembers.Any(m => m.StudentId == s.Id && db.Squads.Any(q => q.Id == m.SquadId && q.MonitorId == mentorId))
                && !db.MentorAssignments.Any(a => a.StudentId == s.Id && a.MentorId == mentorId)).Select(s => s.Id).FirstAsync();
        await AssertErrorAsync(await client.GetAsync($"/api/v1/monitor/my-students/{stranger}", token), HttpStatusCode.Forbidden, "NOT_YOUR_STUDENT");
    }

    [Fact]
    public async Task A_group_session_moves_with_every_student_in_it()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginForTokenAsync("sara.elmasry@mentors.juniorhub.demo");
        Guid id;
        DateTime starts;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            var mentorId = await db.Users.Where(u => u.Email == "sara.elmasry@mentors.juniorhub.demo").Select(u => u.Id).SingleAsync();
            var now = DateTime.UtcNow;
            var group = (await db.MentorSessions.Where(x => x.MentorId == mentorId && x.Type == MentorSessionType.Group && x.CancelledUtc == null && x.StartsUtc > now)
                    .ToListAsync())
                .GroupBy(x => x.StartsUtc).First(g => g.Count() >= 2);
            id = group.First().Id;
            starts = group.Key;
        }

        var to = DateTime.UtcNow.AddDays(40).Date.AddHours(14);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/sessions/{id}/move", token, new { startsUtc = to })).StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            var mentorId = await db.Users.Where(u => u.Email == "sara.elmasry@mentors.juniorhub.demo").Select(u => u.Id).SingleAsync();
            Assert.False(await db.MentorSessions.AnyAsync(x => x.MentorId == mentorId && x.Type == MentorSessionType.Group && x.StartsUtc == starts && x.CancelledUtc == null));
            Assert.True(await db.MentorSessions.CountAsync(x => x.MentorId == mentorId && x.StartsUtc == to) >= 2);
        }
    }

    [Fact]
    public async Task The_calendar_moves_and_cancels_sessions_inside_the_slots_and_time_off_blocks_booking()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        // A mentor with mentees and sessions: the seed's Sara El-Masry.
        var token = await client.LoginForTokenAsync("sara.elmasry@mentors.juniorhub.demo");
        var from = DateTime.UtcNow.AddDays(-20);
        var calendar = await OkAsync(await client.GetAsync($"/api/v1/monitor/calendar?from={from:O}&to={from.AddDays(40):O}", token));
        var sessions = calendar.GetProperty("sessions").EnumerateArray().ToList();
        Assert.NotEmpty(sessions);

        // Weekly slots so a session can move to one.
        var availability = await OkAsync(await client.GetAsync("/api/v1/monitor/availability", token));
        var upcoming = sessions.FirstOrDefault(s => s.GetProperty("startsUtc").GetDateTime() > DateTime.UtcNow);
        if (upcoming.ValueKind == JsonValueKind.Object)
        {
            var id = upcoming.GetProperty("id").GetGuid();
            // Any time the mentor picks (26 Oct 2026), not only a weekly slot; never in the past.
            await AssertErrorAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/sessions/{id}/move", token,
                new { startsUtc = DateTime.UtcNow.AddHours(-2) }), HttpStatusCode.BadRequest, "TIME_IN_PAST");
            var odd = DateTime.UtcNow.AddDays(30).Date.AddHours(3).AddMinutes(17);
            Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/sessions/{id}/move", token,
                new { startsUtc = odd })).StatusCode);
            var moved = await OkAsync(await client.GetAsync($"/api/v1/monitor/calendar?from={odd.AddHours(-1):O}&to={odd.AddHours(1):O}", token));
            Assert.Contains(moved.GetProperty("sessions").EnumerateArray(), x => x.GetProperty("id").GetGuid() == id);
            // Another session can not take the same time.
            var other = sessions.FirstOrDefault(x => x.GetProperty("id").GetGuid() != id && x.GetProperty("startsUtc").GetDateTime() > DateTime.UtcNow);
            if (other.ValueKind == JsonValueKind.Object)
                await AssertErrorAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/sessions/{other.GetProperty("id").GetGuid()}/move", token,
                    new { startsUtc = odd.AddMinutes(20) }), HttpStatusCode.Conflict, "SLOT_TAKEN");
            Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/sessions/{id}/cancel", token)).StatusCode);
        }
        Assert.True(availability.GetProperty("days").GetArrayLength() > 0);

        // Time off: the student can not book that week.
        var start = SchoolCalendar.Today(TimeProvider.System).AddDays(1);
        var off = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/monitor/time-off", token,
            new { startDate = start.ToString("yyyy-MM-dd"), endDate = start.AddDays(13).ToString("yyyy-MM-dd"), reason = "Conference" }));
        var withOff = await OkAsync(await client.GetAsync($"/api/v1/monitor/calendar?from={from:O}&to={from.AddDays(40):O}", token));
        Assert.Single(withOff.GetProperty("timeOff").EnumerateArray());

        var studentToken = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        using (var scope = factory.Services.CreateScope())
        {
            var mentorId = await scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>().Users
                .Where(u => u.Email == "sara.elmasry@mentors.juniorhub.demo").Select(u => u.Id).SingleAsync();
            var slots = await OkAsync(await client.GetAsync($"/api/v1/mentors/{mentorId}/slots", studentToken));
            Assert.Empty(slots.GetProperty("slots").EnumerateArray());
        }

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/time-off/{off.GetProperty("id").GetGuid()}/remove", token)).StatusCode);
    }

    [Fact]
    public async Task An_announcement_reaches_the_squad_now_or_when_scheduled_and_shows_its_read_share()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var (_, _, token) = await MonitorOfAsync(factory, client, DataWizards);

        var page = await OkAsync(await client.GetAsync("/api/v1/monitor/announcements", token));
        var audience = page.GetProperty("squads").EnumerateArray().Single(s => s.GetProperty("squadId").GetGuid() == DataWizards);
        var members = audience.GetProperty("students").GetInt32();

        await AssertErrorAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/monitor/announcements", token,
            new { title = "Hi", body = "Hello", mode = "Now", squadIds = Array.Empty<Guid>(), includeMentees = false }), HttpStatusCode.BadRequest, "NO_RECIPIENTS");

        var sent = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/monitor/announcements", token,
            new { title = "Weekly reminder", body = "Update your board, please.", link = "https://figma.com/file/x", language = "en", squadIds = new[] { DataWizards }, mode = "Now" }));
        Assert.Equal("Sent", sent.GetProperty("status").GetString());
        Assert.Equal(members, sent.GetProperty("recipients").GetInt32());
        Assert.Equal(0, sent.GetProperty("readPercent").GetInt32());

        // A student reads it: in their announcements, and through the notification.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            var member = await db.SquadMembers.Where(m => m.SquadId == DataWizards && m.LeftUtc == null).Select(m => m.StudentId).FirstAsync();
            var email = await db.Users.Where(u => u.Id == member).Select(u => u.Email).SingleAsync();
            var studentToken = await client.LoginForTokenAsync(email);
            var notes = await OkAsync(await client.GetAsync("/api/v1/notifications?limit=5", studentToken));
            var note = notes.EnumerateArray().First(n => n.GetProperty("type").GetString() == "AnnouncementPublished");
            await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/notifications/{note.GetProperty("id").GetGuid()}/read", studentToken));
        }
        var after = await OkAsync(await client.GetAsync("/api/v1/monitor/announcements", token));
        var row = after.GetProperty("announcements").EnumerateArray().Single(a => a.GetProperty("id").GetGuid() == sent.GetProperty("id").GetGuid());
        Assert.True(row.GetProperty("readPercent").GetInt32() > 0);

        var scheduled = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/monitor/announcements", token,
            new { title = "Sprint wrap-up", body = "Demo on Sunday.", squadIds = new[] { DataWizards }, mode = "Schedule", sendAtUtc = DateTime.UtcNow.AddSeconds(2) }));
        Assert.Equal("Scheduled", scheduled.GetProperty("status").GetString());
        await Task.Delay(2500);
        using (var scope = factory.Services.CreateScope())
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<MentorAnnouncementDispatcher>().SendDueAsync(CancellationToken.None));
        var final = await OkAsync(await client.GetAsync("/api/v1/monitor/announcements", token));
        Assert.Equal("Sent", final.GetProperty("announcements").EnumerateArray().Single(a => a.GetProperty("id").GetGuid() == scheduled.GetProperty("id").GetGuid())
            .GetProperty("status").GetString());
    }

    [Fact]
    public async Task Reports_settings_capacity_and_password_for_the_mentor()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var (mentorId, email, token) = await MonitorOfAsync(factory, client, DataWizards);

        var report = await OkAsync(await client.GetAsync($"/api/v1/monitor/reports/squads/{DataWizards}", token));
        Assert.Equal(4, report.GetProperty("sprints").GetArrayLength());
        Assert.True(report.GetProperty("delays").GetInt32() >= 1);
        Assert.True(report.GetProperty("members").GetArrayLength() > 0);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Post, "/api/v1/monitor/reports/exports", token,
            new { squadId = DataWizards, language = "ar" })).StatusCode);
        var again = await OkAsync(await client.GetAsync($"/api/v1/monitor/reports/squads/{DataWizards}", token));
        Assert.Equal(1, again.GetProperty("review").GetProperty("exports").GetInt32());
        var student = report.GetProperty("members")[0].GetProperty("studentId").GetGuid();
        var studentReport = await OkAsync(await client.GetAsync($"/api/v1/monitor/reports/students/{student}", token));
        Assert.True(studentReport.GetProperty("sprints").GetArrayLength() >= 4);

        var settings = await OkAsync(await client.GetAsync("/api/v1/monitor/settings", token));
        Assert.Equal(40, settings.GetProperty("capacity").GetProperty("maxStudents").GetInt32());
        Assert.True(settings.GetProperty("notifications").GetProperty("submission").GetBoolean());
        var saved = await OkAsync(await SendAsync(client, HttpMethod.Put, "/api/v1/monitor/settings/notifications", token,
            new { newSquad = true, submission = false, warning = true, chatMessage = true, adminReply = true }));
        Assert.False(saved.GetProperty("submission").GetBoolean());
        Assert.False((await OkAsync(await client.GetAsync("/api/v1/monitor/settings", token))).GetProperty("notifications").GetProperty("submission").GetBoolean());

        var admin = await client.AdminTokenAsync();
        await AssertErrorAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/mentors/{mentorId}/capacity", admin, new { maxStudents = 0, maxSquads = 3 }),
            HttpStatusCode.BadRequest, "INVALID_CAPACITY");
        await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/mentors/{mentorId}/capacity", admin, new { maxStudents = 25, maxSquads = 3 }));
        Assert.Equal(25, (await OkAsync(await client.GetAsync("/api/v1/monitor/settings", token))).GetProperty("capacity").GetProperty("maxStudents").GetInt32());

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Put, "/api/v1/monitor/me/password", token,
            new { currentPassword = ApiFactory.Password, newPassword = "New-mentor-pass-1!", confirmPassword = "New-mentor-pass-1!" })).StatusCode);
        var changed = await client.LoginForTokenAsync(email, "New-mentor-pass-1!");
        Assert.NotEqual(JsonValueKind.Null, (await OkAsync(await client.GetAsync("/api/v1/monitor/settings", changed))).GetProperty("passwordChangedUtc").ValueKind);
    }
}
