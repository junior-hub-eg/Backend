using System.Text.RegularExpressions;
using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Tracks;

public enum TrackCertificateKind
{
    /// <summary>Every lesson of the track is done.</summary>
    TrackCompletion,

    /// <summary>The student's squad project was completed.</summary>
    Capstone,

    /// <summary>One level of a course is finished: its lessons are done and its exam is passed (26 Oct 2026).</summary>
    CourseLevel,
}

public enum TrackCertificateStatus
{
    /// <summary>The student is eligible; the admin has not signed it yet.</summary>
    Pending,
    Issued,
    Revoked,
}

/// <summary>
/// A track completion or capstone certificate the admin signs (admin certificates, 26 Oct 2026). Found eligible
/// (Pending), signed by an admin (Issued), or withdrawn (Revoked). Anyone can verify an issued or revoked one by its
/// credential id, for example "JH-CRT-4F7K2Q".
/// </summary>
public sealed partial class TrackCertificate : Entity
{
    public const string AdminSignerTitle = "Junior Hub Admin";
    public const int TitleMaxLength = 200;
    public const int ReasonMaxLength = 500;

    private TrackCertificate() { }

    public TrackCertificate(
        Guid studentId, Guid trackId, TrackCertificateKind kind, string title, string credentialId, DateTime requestedUtc,
        Guid? squadId = null, decimal? score = null, Guid? moduleId = null, TrackLevel? level = null)
    {
        if (kind == TrackCertificateKind.CourseLevel && (moduleId is null || level is null))
            throw new ArgumentException("A course level certificate needs its course and level.", nameof(moduleId));
        if (!CredentialFormat().IsMatch(credentialId))
            throw new ArgumentException("Credential id must look like JH-CRT-XXXXXX.", nameof(credentialId));
        if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Title is required.", nameof(title));

        StudentId = studentId;
        TrackId = trackId;
        Kind = kind;
        Title = title.Trim().Length > TitleMaxLength ? title.Trim()[..TitleMaxLength] : title.Trim();
        CredentialId = credentialId;
        RequestedUtc = requestedUtc;
        SquadId = squadId;
        Score = score;
        ModuleId = moduleId;
        Level = level;
        Status = TrackCertificateStatus.Pending;
    }

    public Guid StudentId { get; private set; }
    public Guid TrackId { get; private set; }
    public Track Track { get; private set; } = null!;
    public TrackCertificateKind Kind { get; private set; }
    public string Title { get; private set; } = "";

    /// <summary>Unique, for example "JH-CRT-4F7K2Q".</summary>
    public string CredentialId { get; private set; } = "";
    public TrackCertificateStatus Status { get; private set; }
    public DateTime RequestedUtc { get; private set; }
    public DateTime? IssuedUtc { get; private set; }
    public Guid? IssuedById { get; private set; }
    public DateTime? RevokedUtc { get; private set; }
    public string? RevokeReason { get; private set; }

    /// <summary>The squad of a capstone certificate.</summary>
    public Guid? SquadId { get; private set; }

    /// <summary>The course (a track's module, for example HTML) of a course level certificate.</summary>
    public Guid? ModuleId { get; private set; }

    /// <summary>The finished level of a course level certificate.</summary>
    public TrackLevel? Level { get; private set; }

    /// <summary>The track progress, the project's score or the level exam's score (percent), when known.</summary>
    public decimal? Score { get; private set; }
    public string? SignerName { get; private set; }
    public string? SignerTitle { get; private set; }

    /// <summary>Signs a pending certificate.</summary>
    public void Issue(Guid adminId, string signerName, DateTime nowUtc)
    {
        if (Status != TrackCertificateStatus.Pending) throw new InvalidOperationException("Only a pending certificate can be issued.");
        Status = TrackCertificateStatus.Issued;
        IssuedUtc = nowUtc;
        IssuedById = adminId;
        SignerName = signerName;
        SignerTitle = AdminSignerTitle;
    }

    /// <summary>Withdraws a pending or issued certificate; verification then shows it as revoked.</summary>
    public void Revoke(string reason, DateTime nowUtc)
    {
        if (Status == TrackCertificateStatus.Revoked) throw new InvalidOperationException("The certificate is already revoked.");
        if (string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("A reason is required.", nameof(reason));
        Status = TrackCertificateStatus.Revoked;
        RevokedUtc = nowUtc;
        RevokeReason = reason.Trim();
    }

    public static bool IsCredentialId(string value) => CredentialFormat().IsMatch(value);

    [GeneratedRegex("^JH-CRT-[A-Z0-9]{6}$")]
    private static partial Regex CredentialFormat();
}
