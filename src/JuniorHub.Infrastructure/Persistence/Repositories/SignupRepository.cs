using JuniorHub.Application.Auth.Registration;
using JuniorHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

/// <summary>Lookups for the sign-up page and the mentor or teacher profile a sign-up creates (23 Oct 2026).</summary>
internal sealed class SignupRepository(JuniorHubDbContext db) : ISignupRepository
{
    public async Task<Guid?> GetTrackIdAsync(string code, CancellationToken cancellationToken) =>
        await db.Tracks.Where(t => t.Code == code).Select(t => (Guid?)t.Id).SingleOrDefaultAsync(cancellationToken);

    public Task<bool> SchoolExistsAsync(Guid schoolId, CancellationToken cancellationToken) =>
        db.Schools.AnyAsync(s => s.Id == schoolId, cancellationToken);

    public async Task<SignupOptionsDto> GetOptionsAsync(CancellationToken cancellationToken)
    {
        var tracks = await db.Tracks.AsNoTracking().OrderBy(t => t.SortOrder)
            .Select(t => new SignupTrackDto(t.Code, t.Name)).ToListAsync(cancellationToken);
        var schools = await db.Schools.AsNoTracking().OrderBy(s => s.Name)
            .Select(s => new SignupSchoolDto(s.Id, s.Name, s.City)).ToListAsync(cancellationToken);
        return new SignupOptionsDto(tracks, schools, Enum.GetValues<SchoolSubject>(), Enumerable.Range(1, 12).ToList());
    }

    public void Add(object profile) => db.Add(profile);
}
