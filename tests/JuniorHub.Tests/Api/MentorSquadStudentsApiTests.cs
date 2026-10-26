using System.Net;
using System.Text.Json;
using JuniorHub.Application.Interns;
using JuniorHub.Domain.Enums;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>26 Oct 2026: the monitor sees the students who are in no squad and adds them to an open seat of their squad.</summary>
public sealed class MentorSquadStudentsApiTests
{
    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }

    [Fact]
    public async Task The_monitor_adds_a_student_without_a_squad_to_an_open_seat()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();

        // An in-progress squad with a monitor and a member the admin takes out, which opens a seat.
        Guid squadId, monitorId, studentId;
        string role, monitorEmail, otherMentorEmail;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            // A member whose role is their track's role, so the same seat takes them back.
            var rows = await db.SquadMembers.Where(m => m.LeftUtc == null && m.Squad.MonitorId != null
                    && m.Squad.ProjectStatus == ProjectStatus.InProgress)
                .Select(m => new { m.SquadId, MonitorId = m.Squad.MonitorId!.Value, m.StudentId, m.Role, m.Student.ActiveTrackId })
                .OrderBy(m => m.SquadId).ToListAsync();
            var codes = await db.Tracks.ToDictionaryAsync(t => t.Id, t => t.Code);
            var row = rows.First(r => r.ActiveTrackId is null || SquadRoles.ForTrack(codes[r.ActiveTrackId.Value]) == r.Role);
            (squadId, monitorId, studentId, role) = (row.SquadId, row.MonitorId, row.StudentId, row.Role.ToString());
            monitorEmail = await db.Users.Where(u => u.Id == monitorId).Select(u => u.Email).SingleAsync();
            otherMentorEmail = await db.Users.Where(u => u.Role == UserRole.Mentor && u.Id != monitorId && u.Status == UserStatus.Active)
                .OrderBy(u => u.Email).Select(u => u.Email).FirstAsync();
        }
        await OkAsync(await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/squads/{squadId}/students/{studentId}", admin));

        var mentor = await client.LoginForTokenAsync(monitorEmail);
        var candidates = await OkAsync(await client.GetAsync($"/api/v1/monitor/squads/{squadId}/candidates", mentor));
        Assert.Contains(candidates.GetProperty("students").EnumerateArray(), s => s.GetProperty("id").GetGuid() == studentId);
        var seat = candidates.GetProperty("seats").EnumerateArray().FirstOrDefault(s => s.GetProperty("role").GetString() == role);
        if (seat.ValueKind != JsonValueKind.Undefined)
            Assert.True(seat.GetProperty("filled").GetInt32() < seat.GetProperty("needed").GetInt32());

        var added = await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{squadId}/students", mentor, new { studentId, role });
        Assert.Equal(HttpStatusCode.NoContent, added.StatusCode);
        var after = await OkAsync(await client.GetAsync($"/api/v1/monitor/squads/{squadId}/candidates", mentor));
        Assert.DoesNotContain(after.GetProperty("students").EnumerateArray(), s => s.GetProperty("id").GetGuid() == studentId);

        // The student is in the squad now; adding them again is refused.
        var again = await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{squadId}/students", mentor, new { studentId, role });
        Assert.False(again.IsSuccessStatusCode);

        // Another mentor's squad.
        var other = await client.LoginForTokenAsync(otherMentorEmail);
        var forbidden = await client.GetAsync($"/api/v1/monitor/squads/{squadId}/candidates", other);
        Assert.Equal("NOT_YOUR_SQUAD", (await forbidden.JsonAsync()).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{squadId}/students", other,
            new { studentId, role })).StatusCode);
    }

    [Fact]
    public async Task An_independent_student_can_join_any_squad()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        const string password = "Strong-Pass-123!";

        // A student who signed up alone (no school), added by the admin.
        var student = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/students", admin,
            new { fullName = "Solo Student", email = "solo.student@example.com", password, gender = "Male" }));
        var studentId = student.GetProperty("id").GetGuid();

        Guid squadId;
        string monitorEmail;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            var row = await db.Squads.Where(s => s.MonitorId != null && s.ProjectStatus == ProjectStatus.InProgress && s.Seats == "")
                .Select(s => new { s.Id, s.MonitorId }).OrderBy(s => s.Id).FirstAsync();
            squadId = row.Id;
            monitorEmail = await db.Users.Where(u => u.Id == row.MonitorId).Select(u => u.Email).SingleAsync();
        }

        var mentor = await client.LoginForTokenAsync(monitorEmail);
        var candidates = await OkAsync(await client.GetAsync($"/api/v1/monitor/squads/{squadId}/candidates", mentor));
        Assert.Contains(candidates.GetProperty("students").EnumerateArray(), s => s.GetProperty("id").GetGuid() == studentId);
        Assert.Equal(HttpStatusCode.NoContent,
            (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{squadId}/students", mentor, new { studentId, role = "Frontend" })).StatusCode);
    }

    [Fact]
    public async Task A_student_joins_only_in_the_role_of_their_track()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();

        // A member who learns a track, taken out of their open squad by the admin.
        Guid squadId, studentId;
        SquadRole role;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            var row = await db.SquadMembers.Where(m => m.LeftUtc == null && m.Student.ActiveTrackId != null
                    && m.Squad.ProjectStatus == ProjectStatus.InProgress)
                .Select(m => new { m.SquadId, m.StudentId, TrackId = m.Student.ActiveTrackId!.Value })
                .OrderBy(m => m.SquadId).FirstAsync();
            (squadId, studentId) = (row.SquadId, row.StudentId);
            role = SquadRoles.ForTrack(await db.Tracks.Where(t => t.Id == row.TrackId).Select(t => t.Code).SingleAsync());
        }
        await OkAsync(await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/squads/{squadId}/students/{studentId}", admin));

        var wrong = role == SquadRole.Data ? SquadRole.Frontend : SquadRole.Data;
        var refused = await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/students", admin,
            new { studentId, role = wrong.ToString() });
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("ROLE_NOT_STUDENT_TRACK", (await refused.JsonAsync()).GetProperty("code").GetString());

        var detail = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/students", admin,
            new { studentId, role = role.ToString() }));
        Assert.Contains(detail.GetProperty("students").EnumerateArray(), m => m.GetProperty("id").GetGuid() == studentId
            && m.GetProperty("role").GetString() == role.ToString());
    }
}
