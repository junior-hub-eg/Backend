using System.Data;
using JuniorHub.Application.Common;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>
/// Loads the public, read-only learning catalog for a new database. Unlike the demo seeder, this
/// never creates sample students, passwords, school records, progress, or activity.
/// </summary>
public sealed class CatalogDataService(
    JuniorHubDbContext db,
    TimeProvider clock,
    IOptions<XpOptions> xpOptions)
{
    /// <summary>Seed the catalog once when no tracks exist. Existing data is never reset or overwritten.</summary>
    public async Task<bool> SeedIfEmptyAsync(CancellationToken cancellationToken = default)
    {
        if (await db.Tracks.AnyAsync(cancellationToken)) return false;

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        // Recheck under the transaction in case two app workers start at the same time.
        if (await db.Tracks.AnyAsync(cancellationToken)) return false;

        var seed = DemoSeedBuilder.BuildCatalog(
            SeedContent.Load(), xpOptions.Value, clock.GetUtcNow().UtcDateTime);

        db.AddRange(seed.Tracks.Cast<object>()
            .Concat(seed.TrackVideos)
            .Concat(seed.TrackQuizQuestions)
            .Concat(seed.Modules)
            .Concat(seed.Lessons)
            .Concat(seed.LessonQuestions)
            .Concat(seed.SchoolLessons)
            .Concat(seed.Badges)
            .Concat(seed.LessonLinks)
            .Concat(seed.Mentors)
            .Concat(seed.JobPostings)
            .Concat(seed.RecruitmentQuestions));

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        db.ChangeTracker.Clear();
        return true;
    }
}
