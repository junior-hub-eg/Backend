using JuniorHub.Application.Certificates;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Tracks;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

/// <summary>Track completion, capstone and course level certificates (admin certificates, 26 Oct 2026).</summary>
internal sealed class TrackCertificateRepository(JuniorHubDbContext db) : ITrackCertificateRepository
{
    private sealed class Row
    {
        public required TrackCertificate Certificate { get; init; }
        public required string StudentName { get; init; }
        public string? PhotoUrl { get; init; }
        public required string TrackCode { get; init; }
        public required string TrackName { get; init; }
    }

    private IQueryable<Row> Rows() =>
        from c in db.TrackCertificates.AsNoTracking()
        join s in db.Students on c.StudentId equals s.Id
        join t in db.Tracks on c.TrackId equals t.Id
        select new Row { Certificate = c, StudentName = s.User.FullName, PhotoUrl = s.PhotoUrl, TrackCode = t.Code, TrackName = t.Name };

    private async Task<List<AdminCertificateDto>> ToDtosAsync(List<Row> rows, CancellationToken cancellationToken)
    {
        var moduleIds = rows.Where(r => r.Certificate.ModuleId != null).Select(r => r.Certificate.ModuleId!.Value).Distinct().ToList();
        var courses = moduleIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await db.Modules.AsNoTracking().Where(m => moduleIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.Title, cancellationToken);
        var squadIds = rows.Where(r => r.Certificate.SquadId != null).Select(r => r.Certificate.SquadId!.Value).Distinct().ToList();
        var squads = squadIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await db.Squads.AsNoTracking().Where(q => squadIds.Contains(q.Id)).ToDictionaryAsync(q => q.Id, q => q.Name, cancellationToken);
        return rows.Select(r =>
        {
            var c = r.Certificate;
            return new AdminCertificateDto(c.Id, c.StudentId, r.StudentName, r.PhotoUrl, c.TrackId, r.TrackCode, r.TrackName, c.Kind.ToString(), c.Title,
                c.CredentialId, c.Status.ToString(), c.RequestedUtc, c.IssuedUtc, c.RevokedUtc, c.RevokeReason, c.Score, c.SquadId,
                c.SquadId is { } q ? squads.GetValueOrDefault(q) : null, c.SignerName, c.SignerTitle,
                c.ModuleId is { } m ? courses.GetValueOrDefault(m) : null, c.Level?.ToString());
        }).ToList();
    }

    public async Task<AdminCertificatePageDto> SearchAsync(AdminCertificateFilter filter, int page, int pageSize, CancellationToken cancellationToken)
    {
        filter ??= new AdminCertificateFilter(null, null, null, null);
        var query = Rows();
        if (filter.TrackCode is { } code)
        {
            var upper = code.ToUpperInvariant();
            query = query.Where(r => r.TrackCode == upper);
        }
        if (filter.Kind is { } kind) query = query.Where(r => r.Certificate.Kind == kind);
        if (filter.Search is { } search)
        {
            var term = search.ToLower();
            query = query.Where(r => r.StudentName.ToLower().Contains(term) || r.Certificate.Title.ToLower().Contains(term)
                || r.Certificate.CredentialId.ToLower().Contains(term) || r.TrackName.ToLower().Contains(term));
        }

        var counts = await query.GroupBy(r => r.Certificate.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(cancellationToken);
        int Count(TrackCertificateStatus s) => counts.FirstOrDefault(c => c.Status == s)?.Count ?? 0;

        if (filter.Status is { } status) query = query.Where(r => r.Certificate.Status == status);
        var total = filter.Status is { } only ? Count(only) : counts.Sum(c => c.Count);
        var rows = await query
            .OrderByDescending(r => r.Certificate.IssuedUtc ?? r.Certificate.RequestedUtc).ThenBy(r => r.Certificate.CredentialId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);

        return new AdminCertificatePageDto(await ToDtosAsync(rows, cancellationToken), total, page, pageSize,
            new AdminCertificateCountsDto(counts.Sum(c => c.Count), Count(TrackCertificateStatus.Pending), Count(TrackCertificateStatus.Issued),
                Count(TrackCertificateStatus.Revoked)));
    }

    public async Task<AdminCertificateStatsDto> GetStatsAsync(DateTime monthStartUtc, CancellationToken cancellationToken)
    {
        var all = await db.TrackCertificates.AsNoTracking()
            .Select(c => new { c.TrackId, c.Status, c.IssuedUtc })
            .ToListAsync(cancellationToken);
        var tracks = await db.Tracks.AsNoTracking().OrderBy(t => t.Name).Select(t => new { t.Id, t.Code, t.Name }).ToListAsync(cancellationToken);

        int Of(TrackCertificateStatus s) => all.Count(c => c.Status == s);
        var byTrack = tracks
            .Select(t => new CertificateTrackCountDto(t.Code, t.Name,
                all.Count(c => c.TrackId == t.Id && c.Status == TrackCertificateStatus.Issued),
                all.Count(c => c.TrackId == t.Id && c.Status == TrackCertificateStatus.Pending),
                all.Count(c => c.TrackId == t.Id && c.Status == TrackCertificateStatus.Revoked)))
            .Where(t => t.Issued + t.Pending + t.Revoked > 0)
            .OrderByDescending(t => t.Issued).ThenByDescending(t => t.Pending)
            .ToList();
        return new AdminCertificateStatsDto(Of(TrackCertificateStatus.Issued), Of(TrackCertificateStatus.Pending), Of(TrackCertificateStatus.Revoked),
            all.Count(c => c.Status == TrackCertificateStatus.Issued && c.IssuedUtc >= monthStartUtc), byTrack);
    }

    public async Task<AdminCertificateDto?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var rows = await Rows().Where(r => r.Certificate.Id == id).ToListAsync(cancellationToken);
        return rows.Count == 0 ? null : (await ToDtosAsync(rows, cancellationToken))[0];
    }

    public Task<TrackCertificate?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.TrackCertificates.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<bool> CredentialIdExistsAsync(string credentialId, CancellationToken cancellationToken) =>
        db.TrackCertificates.AnyAsync(c => c.CredentialId == credentialId, cancellationToken);

    public Task<bool> HasActiveAsync(Guid studentId, Guid trackId, TrackCertificateKind kind, CancellationToken cancellationToken) =>
        db.TrackCertificates.AnyAsync(c => c.StudentId == studentId && c.TrackId == trackId && c.Kind == kind
            && c.Status != TrackCertificateStatus.Revoked, cancellationToken);

    public async Task<IReadOnlyList<CertificateCandidate>> GetEligibleAsync(Guid? studentId, CancellationToken cancellationToken)
    {
        var tracks = await db.Tracks.AsNoTracking().Select(t => new { t.Id, t.Code, t.Name }).ToListAsync(cancellationToken);
        var trackByCode = tracks.ToDictionary(t => t.Code.ToUpperInvariant());
        var trackNames = tracks.ToDictionary(t => t.Id, t => t.Name);

        var existingQuery = db.TrackCertificates.AsNoTracking();
        if (studentId is { } only) existingQuery = existingQuery.Where(c => c.StudentId == only);
        var existing = (await existingQuery.Select(c => new { c.StudentId, c.TrackId, c.Kind, c.SquadId }).ToListAsync(cancellationToken))
            .Select(c => (c.StudentId, c.TrackId, c.Kind, c.SquadId)).ToHashSet();

        var candidates = new List<CertificateCandidate>();

        // Track completion: every lesson of the track is done (the same progress as the admin's student page).
        var totals = await db.Lessons.AsNoTracking()
            .Join(db.Modules, l => l.ModuleId, m => m.Id, (l, m) => new { m.TrackId })
            .GroupBy(x => x.TrackId).Select(g => new { TrackId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TrackId, x => x.Count, cancellationToken);
        var doneQuery = db.LessonProgress.AsNoTracking().Where(p => p.CompletedUtc != null);
        if (studentId is { } one) doneQuery = doneQuery.Where(p => p.StudentId == one);
        var done = await doneQuery
            .Join(db.Lessons, p => p.LessonId, l => l.Id, (p, l) => new { p.StudentId, l.ModuleId })
            .Join(db.Modules, x => x.ModuleId, m => m.Id, (x, m) => new { x.StudentId, m.TrackId })
            .GroupBy(x => new { x.StudentId, x.TrackId }).Select(g => new { g.Key.StudentId, g.Key.TrackId, Count = g.Count() })
            .ToListAsync(cancellationToken);
        foreach (var d in done)
        {
            if (!totals.TryGetValue(d.TrackId, out var total) || total == 0 || d.Count < total) continue;
            if (existing.Contains((d.StudentId, d.TrackId, TrackCertificateKind.TrackCompletion, null))) continue;
            candidates.Add(new CertificateCandidate(d.StudentId, d.TrackId, trackNames.GetValueOrDefault(d.TrackId, ""),
                TrackCertificateKind.TrackCompletion, null, null, 100m));
        }

        // Capstone: a completed squad project; the member's role gives the track.
        var membersQuery =
            from m in db.SquadMembers.AsNoTracking()
            join q in db.Squads on m.SquadId equals q.Id
            where q.ProjectStatus == ProjectStatus.Completed
                && (m.LeftUtc == null || q.CompletedUtc == null || m.LeftUtc >= q.CompletedUtc)
            select new { m.StudentId, m.Role, SquadId = q.Id, q.ProjectTitle };
        if (studentId is { } who) membersQuery = membersQuery.Where(m => m.StudentId == who);
        var members = await membersQuery.ToListAsync(cancellationToken);
        var squadIds = members.Select(m => m.SquadId).Distinct().ToList();
        var scores = (await db.SquadReviews.AsNoTracking()
                .Where(r => squadIds.Contains(r.SquadId) && r.Decision == ReviewDecision.Approved && r.AverageScore != null)
                .Select(r => new { r.SquadId, r.CreatedUtc, r.AverageScore })
                .ToListAsync(cancellationToken))
            .GroupBy(r => r.SquadId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.CreatedUtc).First().AverageScore);
        foreach (var m in members)
        {
            if (!trackByCode.TryGetValue(m.Role.ToString().ToUpperInvariant(), out var track)) continue;
            if (existing.Contains((m.StudentId, track.Id, TrackCertificateKind.Capstone, m.SquadId))) continue;
            if (candidates.Any(c => c.StudentId == m.StudentId && c.SquadId == m.SquadId)) continue;
            candidates.Add(new CertificateCandidate(m.StudentId, track.Id, track.Name, TrackCertificateKind.Capstone, m.SquadId, m.ProjectTitle,
                ScorePercent(scores.GetValueOrDefault(m.SquadId))));
        }

        return candidates;
    }

    /// <summary>Review scores go from 1 to 5; certificates show percent.</summary>
    private static decimal? ScorePercent(decimal? score) => score is { } s ? Math.Round(s * 20m, 1) : null;

    public async Task<IReadOnlyList<CourseLevelProgress>> GetCourseLevelProgressAsync(Guid? studentId, CancellationToken cancellationToken)
    {
        // The lessons of each course level.
        var levels = await db.Lessons.AsNoTracking()
            .GroupBy(l => new { l.ModuleId, l.Level }).Select(g => new { g.Key.ModuleId, g.Key.Level, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var lessonCounts = levels.ToDictionary(x => (x.ModuleId, x.Level), x => x.Count);

        // What each student finished in each course level they started.
        var doneQuery = db.LessonProgress.AsNoTracking().Where(p => p.CompletedUtc != null);
        if (studentId is { } one) doneQuery = doneQuery.Where(p => p.StudentId == one);
        var done = await doneQuery
            .Join(db.Lessons, p => p.LessonId, l => l.Id, (p, l) => new { p.StudentId, l.ModuleId, l.Level })
            .GroupBy(x => new { x.StudentId, x.ModuleId, x.Level })
            .Select(g => new { g.Key.StudentId, g.Key.ModuleId, g.Key.Level, Count = g.Count() })
            .ToListAsync(cancellationToken);
        if (done.Count == 0) return [];

        var students = done.Select(d => d.StudentId).Distinct().ToList();
        var exams = (await db.LevelExamAttempts.AsNoTracking()
                .Where(a => a.Passed && students.Contains(a.StudentId))
                .Select(a => new { a.StudentId, a.ModuleId, a.Level, a.Score, a.Total })
                .ToListAsync(cancellationToken))
            .GroupBy(a => (a.StudentId, a.ModuleId, a.Level))
            .ToDictionary(g => g.Key, g => g.Max(a => Math.Round(a.Score * 100m / a.Total, 1)));
        var issued = (await db.TrackCertificates.AsNoTracking()
                .Where(c => c.Kind == TrackCertificateKind.CourseLevel && students.Contains(c.StudentId))
                .Select(c => new { c.StudentId, c.ModuleId, c.Level })
                .ToListAsync(cancellationToken))
            .Select(c => (c.StudentId, c.ModuleId!.Value, c.Level!.Value)).ToHashSet();
        var modules = await db.Modules.AsNoTracking()
            .Select(m => new { m.Id, m.Title, m.TrackId, TrackName = m.Track.Name })
            .ToDictionaryAsync(m => m.Id, cancellationToken);

        return done
            .Where(d => modules.ContainsKey(d.ModuleId))
            .Select(d =>
            {
                var m = modules[d.ModuleId];
                return new CourseLevelProgress(d.StudentId, m.TrackId, m.TrackName, d.ModuleId, m.Title, d.Level,
                    lessonCounts.GetValueOrDefault((d.ModuleId, d.Level)), d.Count,
                    exams.TryGetValue((d.StudentId, d.ModuleId, d.Level), out var score) ? score : null,
                    issued.Contains((d.StudentId, d.ModuleId, d.Level)));
            })
            .ToList();
    }

    public async Task<CertificateTrackRef?> GetTrackAsync(string code, CancellationToken cancellationToken)
    {
        var upper = code.ToUpperInvariant();
        return await db.Tracks.AsNoTracking().Where(t => t.Code == upper).Select(t => new CertificateTrackRef(t.Id, t.Code, t.Name))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<decimal> GetTrackProgressAsync(Guid studentId, Guid trackId, CancellationToken cancellationToken)
    {
        var total = await db.Lessons.AsNoTracking().CountAsync(l => l.Module.TrackId == trackId, cancellationToken);
        if (total == 0) return 0;
        var done = await db.LessonProgress.AsNoTracking()
            .CountAsync(p => p.StudentId == studentId && p.CompletedUtc != null && p.Lesson.Module.TrackId == trackId, cancellationToken);
        return Math.Round(Math.Min(done, total) * 100m / total, 1);
    }

    public async Task<CertificateSquadRef?> GetLatestCompletedSquadAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var squad = await (
                from m in db.SquadMembers.AsNoTracking()
                join q in db.Squads on m.SquadId equals q.Id
                where m.StudentId == studentId && q.ProjectStatus == ProjectStatus.Completed
                orderby q.CompletedUtc descending
                select new { q.Id, q.ProjectTitle })
            .FirstOrDefaultAsync(cancellationToken);
        if (squad is null) return null;
        var score = await db.SquadReviews.AsNoTracking()
            .Where(r => r.SquadId == squad.Id && r.Decision == ReviewDecision.Approved)
            .OrderByDescending(r => r.CreatedUtc).Select(r => r.AverageScore).FirstOrDefaultAsync(cancellationToken);
        return new CertificateSquadRef(squad.Id, squad.ProjectTitle, ScorePercent(score));
    }

    private static PublicTrackCertificate ToPublic(Row r) => new(
        r.Certificate.CredentialId, r.StudentName, r.Certificate.Title, r.TrackCode, r.TrackName, r.Certificate.Kind, r.Certificate.Status,
        r.Certificate.Score, r.Certificate.IssuedUtc!.Value, r.Certificate.RevokedUtc, r.Certificate.SignerName, r.Certificate.SignerTitle);

    public async Task<PublicTrackCertificate?> GetPublicAsync(string credentialId, CancellationToken cancellationToken)
    {
        var upper = credentialId.ToUpperInvariant();
        var row = await Rows().Where(r => r.Certificate.CredentialId == upper && r.Certificate.IssuedUtc != null).FirstOrDefaultAsync(cancellationToken);
        return row is null ? null : ToPublic(row);
    }

    public async Task<IReadOnlyList<PublicTrackCertificate>> GetIssuedForStudentAsync(Guid studentId, CancellationToken cancellationToken) =>
        (await Rows().Where(r => r.Certificate.StudentId == studentId && r.Certificate.Status == TrackCertificateStatus.Issued)
            .OrderByDescending(r => r.Certificate.IssuedUtc).ToListAsync(cancellationToken))
        .Select(ToPublic).ToList();

    public void Add(TrackCertificate certificate) => db.TrackCertificates.Add(certificate);
}
