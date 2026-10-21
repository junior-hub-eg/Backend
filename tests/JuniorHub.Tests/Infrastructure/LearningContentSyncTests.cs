using JuniorHub.Application.Abstractions;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using JuniorHub.Tests.Api;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Tests.Infrastructure;

/// <summary>
/// The live database already has data, so new courses reach it through the content sync at start-up (21 Oct 2026),
/// without a reset and without touching student progress.
/// </summary>
public sealed class LearningContentSyncTests
{
    [Fact]
    public async Task Missing_courses_and_lessons_are_added_and_existing_ones_updated()
    {
        await using var factory = new ApiFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var progressBefore = await db.LessonProgress.CountAsync();

        // An older database: one course is missing, and another has an old title.
        var react = await db.Modules.SingleAsync(m => m.Title == "React");
        var reactLessons = await db.Lessons.Where(l => l.ModuleId == react.Id).ToListAsync();
        db.LessonQuestions.RemoveRange(db.LessonQuestions.Where(q => reactLessons.Select(l => l.Id).Contains(q.LessonId)));
        db.Lessons.RemoveRange(reactLessons);
        db.Modules.Remove(react);
        var javascript = await db.Modules.SingleAsync(m => m.Title == "JavaScript");
        javascript.Title = "Module 1: Thinking in code";
        await db.SaveChangesAsync();

        var service = (DemoDataService)scope.ServiceProvider.GetRequiredService<IDemoDataService>();
        await service.SyncLearningContentAsync(CancellationToken.None);
        db.ChangeTracker.Clear();

        Assert.True(await db.Modules.AnyAsync(m => m.Title == "React"));
        Assert.Equal(3, await db.Lessons.CountAsync(l => l.ModuleId == react.Id));
        Assert.Equal("JavaScript", (await db.Modules.SingleAsync(m => m.Id == javascript.Id)).Title);
        Assert.Equal(115, await db.Lessons.CountAsync());
        Assert.Equal(progressBefore, await db.LessonProgress.CountAsync());

        // Running it again changes nothing.
        await service.SyncLearningContentAsync(CancellationToken.None);
        Assert.Equal(38, await db.Modules.CountAsync());
    }
}
