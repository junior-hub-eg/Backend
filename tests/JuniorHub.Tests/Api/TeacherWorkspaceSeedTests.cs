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
}
