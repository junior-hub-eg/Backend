using System.Net;
using System.Text.Json;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Mentorship;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>The admin's view of the mentors' sessions, availability and feedback (26 Oct 2026).</summary>
public sealed class AdminMentorSessionsApiTests
{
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

    private sealed record Seeded(Guid MentorId, string Email, Guid Upcoming, Guid Completed, Guid NoShow, Guid Cancelled, Guid StudentA, Guid StudentB);

    /// <summary>A new mentor (no seed data) with two slots, a time off, and four sessions: upcoming, completed (reviewed), no-show and cancelled.</summary>
    private static async Task<Seeded> SeedMentorAsync(ApiFactory factory, HttpClient client, string admin)
    {
        var email = $"mentor.{Guid.NewGuid():N}@mentors.juniorhub.test";
        var created = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/mentors", admin,
            new { fullName = "Hala Nabil", email, password = "Mentor-pass-1!", title = "Senior QA Engineer", trackCode = "TESTING" }));
        var mentorId = created.GetProperty("id").GetGuid();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var students = await db.Students.OrderBy(s => s.Id).Select(s => s.Id).Take(2).ToListAsync();
        var now = DateTime.UtcNow;

        var mentor = await db.Mentors.SingleAsync(m => m.Id == mentorId);
        mentor.Bio = "Ten years of testing web apps.";
        mentor.Skills = "Playwright, Cypress";
        mentor.MeetingLink = "https://meet.example.com/hala";
        db.MentorSlots.Add(new MentorSlot(mentorId, DayOfWeek.Sunday, "16:00"));
        db.MentorSlots.Add(new MentorSlot(mentorId, DayOfWeek.Tuesday, "17:30"));
        db.MentorTimeOffs.Add(new MentorTimeOff(mentorId, DateOnly.FromDateTime(now.AddDays(10)), DateOnly.FromDateTime(now.AddDays(12)), "Conference", now));

        var upcoming = new MentorSession(mentorId, students[0], MentorSessionType.OneToOne, now.AddDays(2), now);
        upcoming.UpdateDetails("Test plans", null, "https://meet.example.com/s1", null, null, null);
        var completed = new MentorSession(mentorId, students[0], MentorSessionType.OneToOne, now.AddDays(-3), now.AddDays(-5));
        var noShow = new MentorSession(mentorId, students[1], MentorSessionType.OneToOne, now.AddDays(-2), now.AddDays(-5));
        noShow.MarkNoShow(now);
        var cancelled = new MentorSession(mentorId, students[1], MentorSessionType.OneToOne, now.AddDays(4), now);
        cancelled.Cancel(now);
        db.MentorSessions.AddRange(upcoming, completed, noShow, cancelled);
        db.SessionFeedbacks.Add(new SessionFeedback(completed.Id, students[0], mentorId, 4, "Very clear explanations.", now.AddDays(-2)));
        await db.SaveChangesAsync();
        return new Seeded(mentorId, email, upcoming.Id, completed.Id, noShow.Id, cancelled.Id, students[0], students[1]);
    }

    [Fact]
    public async Task Lists_sessions_across_mentors_with_filters_upcoming_first()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var s = await SeedMentorAsync(factory, client, admin);

        var all = await OkAsync(await client.GetAsync($"/api/v1/admin/sessions?mentorId={s.MentorId}", admin));
        Assert.Equal(4, all.GetProperty("total").GetInt32());
        var items = all.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(s.Upcoming, items[0].GetProperty("id").GetGuid());
        Assert.Equal("Upcoming", items[0].GetProperty("status").GetString());
        Assert.Equal("Test plans", items[0].GetProperty("title").GetString());
        Assert.Equal("https://meet.example.com/s1", items[0].GetProperty("meetingLink").GetString());
        Assert.Equal("Hala Nabil", items[0].GetProperty("mentorName").GetString());
        Assert.Equal(s.StudentA, items[0].GetProperty("students")[0].GetProperty("id").GetGuid());
        // Upcoming sessions first, then the past ones newest first.
        Assert.Equal(s.Cancelled, items[1].GetProperty("id").GetGuid());
        Assert.Equal(s.NoShow, items[2].GetProperty("id").GetGuid());
        Assert.Equal(s.Completed, items[3].GetProperty("id").GetGuid());
        // The mentor's own link stands in when the session has none.
        Assert.Equal("https://meet.example.com/hala", items[3].GetProperty("meetingLink").GetString());

        var upcoming = await OkAsync(await client.GetAsync($"/api/v1/admin/sessions?mentorId={s.MentorId}&status=Upcoming", admin));
        Assert.Equal(s.Upcoming, Assert.Single(upcoming.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());
        var noShows = await OkAsync(await client.GetAsync($"/api/v1/admin/sessions?mentorId={s.MentorId}&status=NoShow", admin));
        Assert.Equal(s.NoShow, Assert.Single(noShows.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());

        var from = DateTime.UtcNow.AddDays(-2.5);
        var to = DateTime.UtcNow.AddDays(3);
        var ranged = await OkAsync(await client.GetAsync($"/api/v1/admin/sessions?mentorId={s.MentorId}&fromUtc={from:O}&toUtc={to:O}".Replace("+", "%2B"), admin));
        Assert.Equal(2, ranged.GetProperty("total").GetInt32());

        var paged = await OkAsync(await client.GetAsync($"/api/v1/admin/sessions?mentorId={s.MentorId}&page=2&pageSize=3", admin));
        Assert.Equal(4, paged.GetProperty("total").GetInt32());
        Assert.Single(paged.GetProperty("items").EnumerateArray());

        var everyone = await OkAsync(await client.GetAsync("/api/v1/admin/sessions?status=Upcoming&pageSize=3", admin));
        Assert.True(everyone.GetProperty("total").GetInt32() >= 1);
    }

    [Fact]
    public async Task The_mentor_profile_has_the_real_numbers_and_the_feedback_list()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var s = await SeedMentorAsync(factory, client, admin);

        var p = await OkAsync(await client.GetAsync($"/api/v1/admin/mentors/{s.MentorId}/profile", admin));
        Assert.Equal("Ten years of testing web apps.", p.GetProperty("bio").GetString());
        Assert.Equal(s.Email, p.GetProperty("email").GetString());
        Assert.NotEqual(JsonValueKind.Null, p.GetProperty("joinedUtc").ValueKind);
        Assert.Equal(["Playwright", "Cypress"], p.GetProperty("skills").EnumerateArray().Select(x => x.GetString()!).ToArray());
        Assert.Equal(40, p.GetProperty("maxStudents").GetInt32());
        Assert.Equal(0, p.GetProperty("currentStudents").GetInt32());
        var slots = p.GetProperty("availability").EnumerateArray().ToList();
        Assert.Equal(2, slots.Count);
        Assert.Equal(0, slots[0].GetProperty("dayOfWeek").GetInt32());
        Assert.Equal("16:45", slots[0].GetProperty("endTime").GetString());
        Assert.Equal(1.5, p.GetProperty("weeklyAvailableHours").GetDouble());
        Assert.Equal("Conference", Assert.Single(p.GetProperty("timeOff").EnumerateArray()).GetProperty("reason").GetString());
        Assert.Equal(4m, p.GetProperty("averageRating").GetDecimal());
        Assert.Equal(1, p.GetProperty("ratingsCount").GetInt32());
        Assert.Equal([0, 1, 0, 0, 0], p.GetProperty("ratingBreakdown").EnumerateArray().Select(x => x.GetInt32()).ToArray());
        Assert.Equal(100, p.GetProperty("feedbackRatePercent").GetInt32());
        Assert.Equal(1, p.GetProperty("sessionsCompleted").GetInt32());
        Assert.Equal(1, p.GetProperty("sessionsUpcoming").GetInt32());
        Assert.Equal(1, p.GetProperty("sessionsNoShow").GetInt32());
        Assert.Equal(1, p.GetProperty("sessionsCancelled").GetInt32());
        Assert.Equal(0.75, p.GetProperty("mentoringHours").GetDouble());

        var feedback = await OkAsync(await client.GetAsync($"/api/v1/admin/mentors/{s.MentorId}/feedback?page=1", admin));
        Assert.Equal(1, feedback.GetProperty("total").GetInt32());
        var row = Assert.Single(feedback.GetProperty("items").EnumerateArray());
        Assert.Equal(4, row.GetProperty("rating").GetInt32());
        Assert.Equal("Very clear explanations.", row.GetProperty("comment").GetString());
        Assert.Equal(s.StudentA, row.GetProperty("studentId").GetGuid());
        Assert.False(string.IsNullOrEmpty(row.GetProperty("studentName").GetString()));

        await AssertErrorAsync(await client.GetAsync($"/api/v1/admin/mentors/{Guid.NewGuid()}/profile", admin), HttpStatusCode.NotFound, "MENTOR_NOT_FOUND");
        await AssertErrorAsync(await client.GetAsync($"/api/v1/admin/mentors/{Guid.NewGuid()}/feedback", admin), HttpStatusCode.NotFound, "MENTOR_NOT_FOUND");
    }

    [Fact]
    public async Task The_admin_sets_the_capacity_with_max_students_only()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var s = await SeedMentorAsync(factory, client, admin);

        var saved = await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/mentors/{s.MentorId}/capacity", admin, new { maxStudents = 12 }));
        Assert.Equal(12, saved.GetProperty("maxStudents").GetInt32());
        Assert.Equal(5, saved.GetProperty("maxSquads").GetInt32());
        var p = await OkAsync(await client.GetAsync($"/api/v1/admin/mentors/{s.MentorId}/profile", admin));
        Assert.Equal(12, p.GetProperty("maxStudents").GetInt32());
        await AssertErrorAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/mentors/{s.MentorId}/capacity", admin, new { maxStudents = 0 }),
            HttpStatusCode.BadRequest, "INVALID_CAPACITY");
    }

    [Fact]
    public async Task The_admin_cancels_a_session_and_the_student_and_mentor_are_told()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var s = await SeedMentorAsync(factory, client, admin);

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/mentors/{s.MentorId}/sessions/{s.Upcoming}/cancel", admin,
            new { reason = "Mentor is sick" })).StatusCode);
        var cancelled = await OkAsync(await client.GetAsync($"/api/v1/admin/sessions?mentorId={s.MentorId}&status=Cancelled", admin));
        Assert.Equal(2, cancelled.GetProperty("total").GetInt32());

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            var told = await db.Notifications.Where(n => n.Type == NotificationType.SessionCancelled && (n.RecipientId == s.StudentA || n.RecipientId == s.MentorId))
                .ToListAsync();
            Assert.Contains(told, n => n.RecipientId == s.StudentA && n.TextEn!.Contains("Mentor is sick"));
            Assert.Contains(told, n => n.RecipientId == s.MentorId);
        }

        await AssertErrorAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/mentors/{s.MentorId}/sessions/{s.Upcoming}/cancel", admin, new { }),
            HttpStatusCode.Conflict, "SESSION_CANCELLED");
        await AssertErrorAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/mentors/{Guid.NewGuid()}/sessions/{s.Completed}/cancel", admin, new { }),
            HttpStatusCode.NotFound, "SESSION_NOT_FOUND");
    }

    [Theory]
    [InlineData("/api/v1/admin/sessions")]
    [InlineData("/api/v1/admin/mentors/00000000-0000-0000-0000-000000000001/profile")]
    [InlineData("/api/v1/admin/mentors/00000000-0000-0000-0000-000000000001/feedback")]
    public async Task Only_the_admin_can_open_them(string path)
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
        var student = await client.LoginForTokenAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path, student)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Post,
            $"/api/v1/admin/mentors/{Guid.NewGuid()}/sessions/{Guid.NewGuid()}/cancel", student, new { })).StatusCode);
    }
}
