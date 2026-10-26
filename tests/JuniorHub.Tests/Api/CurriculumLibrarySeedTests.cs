using System.Text.Json;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Tests.Api;

/// <summary>The starter curriculum (26 Oct 2026): every subject and grade has units, lessons and activities.</summary>
public sealed class CurriculumLibrarySeedTests
{
    private static async Task<JsonElement> CurriculumAsync(HttpClient client, string token, string subject, int grade)
    {
        var response = await client.GetAsync($"/api/v1/teacher/curriculum?subject={subject}&grade={grade}", token);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.JsonAsync();
    }

    [Theory]
    [InlineData("Math", 3, "Adding and Subtracting")]
    [InlineData("Math", 8, "Linear Equations")]
    [InlineData("Science", 5, "Living Things")]
    [InlineData("Physics", 11, "Mechanics")]
    [InlineData("Language", 2, "Letters and Words")]
    public async Task Each_subject_and_grade_has_a_full_plan(string subject, int grade, string firstUnit)
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        // Twice: the second run adds nothing.
        for (var run = 0; run < 2; run++)
        {
            using var fill = factory.Services.CreateScope();
            if (run == 0) await new TeacherWorkspaceSeed(fill.ServiceProvider.GetRequiredService<JuniorHubDbContext>(), TimeProvider.System).FillAsync(CancellationToken.None);
            await new CurriculumLibrarySeed(fill.ServiceProvider.GetRequiredService<JuniorHubDbContext>(), TimeProvider.System).FillAsync(CancellationToken.None);
        }
        var units = await CurriculumAsync(client, await client.LoginForTokenAsync(TeacherWorkspaceSeed.TeacherEmail), subject, grade);

        Assert.Equal(2, units.GetArrayLength());
        Assert.Equal(firstUnit, units[0].GetProperty("titleEn").GetString());
        foreach (var unit in units.EnumerateArray())
        {
            Assert.Equal(grade, unit.GetProperty("grade").GetInt32());
            Assert.Equal(2, unit.GetProperty("lessons").GetArrayLength());
            foreach (var lesson in unit.GetProperty("lessons").EnumerateArray())
            {
                Assert.Equal(2, lesson.GetProperty("problems").GetArrayLength());
                foreach (var problem in lesson.GetProperty("problems").EnumerateArray())
                {
                    Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("titleAr").GetString()));
                    Assert.True(JsonDocument.Parse(problem.GetProperty("stepsJson").GetString()!).RootElement.GetArrayLength() >= 2);
                    Assert.Contains(problem.GetProperty("answer").GetString()!, problem.GetProperty("acceptedFormatsJson").GetString()!);
                }
            }
        }
    }
}
