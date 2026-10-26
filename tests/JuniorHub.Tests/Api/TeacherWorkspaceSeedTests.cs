using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Tests.Api;

/// <summary>Review notes of 25 Oct 2026: a demo teacher signs in to classes with assignments, answers, questions and a plan.</summary>
public sealed class TeacherWorkspaceSeedTests
{
    [Fact]
    public async Task The_demo_teacher_has_a_full_workspace_and_filling_again_adds_nothing()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        using (var fill = factory.Services.CreateScope())
            await new TeacherWorkspaceSeed(fill.ServiceProvider.GetRequiredService<JuniorHubDbContext>(), TimeProvider.System).FillAsync(CancellationToken.None);

        var teacher = await client.LoginForTokenAsync(TeacherWorkspaceSeed.TeacherEmail);
        var classes = await (await client.GetAsync("/api/v1/teacher/classes", teacher)).JsonAsync();
        Assert.True(classes.GetArrayLength() > 0);
        var assignments = await (await client.GetAsync("/api/v1/teacher/assignments", teacher)).JsonAsync();
        Assert.Equal(classes.GetArrayLength() * 3, assignments.GetArrayLength());
        var questions = await (await client.GetAsync("/api/v1/teacher/questions", teacher)).JsonAsync();
        Assert.True(questions.GetArrayLength() > 0);
        // The Students page: every student of the classes with progress, and the counts of the filters.
        var students = await (await client.GetAsync("/api/v1/teacher/students", teacher)).JsonAsync();
        var stats = students.GetProperty("stats");
        Assert.Equal(students.GetProperty("students").GetArrayLength(), stats.GetProperty("total").GetInt32());
        Assert.Equal(stats.GetProperty("total").GetInt32(),
            stats.GetProperty("needsAssistance").GetInt32() + stats.GetProperty("onTrack").GetInt32() + stats.GetProperty("topQuartile").GetInt32());
        Assert.Contains(students.GetProperty("students").EnumerateArray(), s => s.GetProperty("mastery").ValueKind == System.Text.Json.JsonValueKind.Number);
        var oneClass = classes[0].GetProperty("id").GetGuid();
        var filtered = await (await client.GetAsync($"/api/v1/teacher/students?classId={oneClass}", teacher)).JsonAsync();
        Assert.All(filtered.GetProperty("students").EnumerateArray(), s => Assert.Equal(oneClass, s.GetProperty("classId").GetGuid()));

        var dashboard = await client.GetAsync("/api/v1/teacher/dashboard", teacher);
        Assert.True(dashboard.IsSuccessStatusCode, await dashboard.Content.ReadAsStringAsync());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var before = (await db.Assignments.CountAsync(), await db.AssignmentSubmissions.CountAsync(), await db.Users.CountAsync());
        await new TeacherWorkspaceSeed(db, TimeProvider.System).FillAsync(CancellationToken.None);
        Assert.Equal(before, (await db.Assignments.CountAsync(), await db.AssignmentSubmissions.CountAsync(), await db.Users.CountAsync()));
    }

    [Fact]
    public async Task A_real_teacher_who_added_one_event_still_gets_the_calendar_channels_and_messages()
    {
        await using var factory = new ApiFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var school = await db.Schools.OrderBy(s => s.CreatedUtc).FirstAsync();
        var user = JuniorHub.Domain.People.User.Register(Guid.NewGuid(), "real.teacher@example.com", "hash", "Real Teacher", "01000000077",
            DateTime.UtcNow.AddDays(-3), JuniorHub.Domain.Enums.UserRole.Teacher);
        user.ConfirmEmail();
        user.Approve();
        db.Users.Add(user);
        db.Teachers.Add(new JuniorHub.Domain.People.Teacher(user.Id, school.Id, [JuniorHub.Domain.Enums.SchoolSubject.Math], [3, 9]));
        db.TeacherEvents.Add(new JuniorHub.Domain.Teaching.TeacherEvent
        {
            TeacherId = user.Id, Title = "My own lesson", StartUtc = DateTime.UtcNow.AddDays(1), EndUtc = DateTime.UtcNow.AddDays(1).AddHours(1), CreatedUtc = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        await new TeacherWorkspaceSeed(db, TimeProvider.System).FillAsync(CancellationToken.None);
        Assert.True(await db.TeacherEvents.CountAsync(e => e.TeacherId == user.Id) > 1);
        Assert.True(await db.ClassChannelMessages.AnyAsync(m => m.SenderId == user.Id && m.IsBroadcast));
        Assert.True(await db.DirectMessages.AnyAsync(m => m.RecipientId == user.Id));
        Assert.True(await db.Assignments.AnyAsync(a => a.TeacherId == user.Id));

        var events = await db.TeacherEvents.CountAsync(e => e.TeacherId == user.Id);
        await new TeacherWorkspaceSeed(db, TimeProvider.System).FillAsync(CancellationToken.None);
        Assert.Equal(events, await db.TeacherEvents.CountAsync(e => e.TeacherId == user.Id));
    }
}
