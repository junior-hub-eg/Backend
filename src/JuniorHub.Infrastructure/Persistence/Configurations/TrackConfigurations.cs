using JuniorHub.Domain.Discovery;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;
using JuniorHub.Domain.Tracks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JuniorHub.Infrastructure.Persistence.Configurations;

// M2 Tracks and discovery (JH-DCS §4.2)

internal sealed class TrackConfiguration : IEntityTypeConfiguration<Track>
{
    public void Configure(EntityTypeBuilder<Track> builder)
    {
        builder.Property(x => x.Code).HasMaxLength(20);
        builder.Property(x => x.Name).HasMaxLength(60);
        builder.Property(x => x.ShortDescription).HasMaxLength(200);
        builder.Property(x => x.DiscoveryProfile).HasMaxLength(2000);
        builder.Property(x => x.IconKey).HasMaxLength(40);
        builder.HasIndex(x => x.Code).IsUnique();

        builder.HasMany(x => x.Videos).WithOne(x => x.Track).HasForeignKey(x => x.TrackId);
        builder.HasMany(x => x.QuizQuestions).WithOne().HasForeignKey(x => x.TrackId);
    }
}

internal sealed class TrackVideoConfiguration : IEntityTypeConfiguration<TrackVideo>
{
    public void Configure(EntityTypeBuilder<TrackVideo> builder)
    {
        builder.Property(x => x.Title).HasMaxLength(120);
        builder.Property(x => x.FileUrl).HasMaxLength(500);
        builder.Property(x => x.PosterUrl).HasMaxLength(500);
    }
}

internal sealed class TrackVideoViewConfiguration : IEntityTypeConfiguration<TrackVideoView>
{
    public void Configure(EntityTypeBuilder<TrackVideoView> builder)
    {
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId);
        builder.HasOne(x => x.TrackVideo).WithMany().HasForeignKey(x => x.TrackVideoId);
        builder.HasIndex(x => new { x.StudentId, x.TrackVideoId }).IsUnique();
    }
}

internal sealed class TrackQuizQuestionConfiguration : IEntityTypeConfiguration<TrackQuizQuestion>
{
    public void Configure(EntityTypeBuilder<TrackQuizQuestion> builder)
    {
        builder.Property(x => x.Prompt).HasMaxLength(500);
        builder.Property(x => x.Explanation).HasMaxLength(300);
    }
}

internal sealed class TrackQuizAttemptConfiguration : IEntityTypeConfiguration<TrackQuizAttempt>
{
    public void Configure(EntityTypeBuilder<TrackQuizAttempt> builder)
    {
        builder.Property(x => x.Answers).HasColumnName("AnswersJson");
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId);
        builder.HasOne<Track>().WithMany().HasForeignKey(x => x.TrackId);
    }
}

internal sealed class DiscoveryInterviewConfiguration : IEntityTypeConfiguration<DiscoveryInterview>
{
    public void Configure(EntityTypeBuilder<DiscoveryInterview> builder)
    {
        builder.Property(x => x.AiSummary).HasMaxLength(1500);
        builder.Property(x => x.PromptVersion).HasMaxLength(60);
        builder.Property(x => x.ModelId).HasMaxLength(80);

        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId);
        builder.HasOne<Track>().WithMany().HasForeignKey(x => x.ChosenTrackId);
        builder.HasMany(x => x.Answers).WithOne().HasForeignKey(x => x.InterviewId);
        builder.HasMany(x => x.Recommendations).WithOne().HasForeignKey(x => x.InterviewId);
    }
}

internal sealed class DiscoveryAnswerConfiguration : IEntityTypeConfiguration<DiscoveryAnswer>
{
    public void Configure(EntityTypeBuilder<DiscoveryAnswer> builder)
    {
        // No audio column, ever (BR-05, DR-08).
        builder.Property(x => x.QuestionText).HasMaxLength(500);
        builder.Property(x => x.Transcript).HasMaxLength(4000);

        // DR-07
        builder.HasIndex(x => new { x.InterviewId, x.OrderIndex }).IsUnique();
    }
}

internal sealed class DiscoveryRecommendationConfiguration : IEntityTypeConfiguration<DiscoveryRecommendation>
{
    public void Configure(EntityTypeBuilder<DiscoveryRecommendation> builder)
    {
        builder.Property(x => x.Reason).HasMaxLength(300);
        builder.Property(x => x.LevelReason).HasMaxLength(300);
        builder.HasOne(x => x.Track).WithMany().HasForeignKey(x => x.TrackId);

        // DR-06
        builder.HasIndex(x => new { x.InterviewId, x.Rank }).IsUnique();
    }
}

internal sealed class StudentTrackConfiguration : IEntityTypeConfiguration<StudentTrack>
{
    public void Configure(EntityTypeBuilder<StudentTrack> builder)
    {
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId);
        builder.HasOne(x => x.Track).WithMany().HasForeignKey(x => x.TrackId);

        // Several tracks at once (16 Oct 2026, replacing DR-02), but each track is Active at most once per student.
        builder.HasIndex(x => new { x.StudentId, x.TrackId }).IsUnique()
            .HasFilter($"[{nameof(StudentTrack.Status)}] = N'{StudentTrackStatus.Active}'");
    }
}

/// <summary>Track completion and capstone certificates the admin signs (26 Oct 2026).</summary>
internal sealed class TrackChangeRequestConfiguration : IEntityTypeConfiguration<TrackChangeRequest>
{
    public void Configure(EntityTypeBuilder<TrackChangeRequest> builder)
    {
        builder.HasOne<JuniorHub.Domain.People.Student>().WithMany().HasForeignKey(x => x.StudentId);
        builder.HasOne<Track>().WithMany().HasForeignKey(x => x.CurrentTrackId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Track>().WithMany().HasForeignKey(x => x.RequestedTrackId).OnDelete(DeleteBehavior.NoAction);
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.HasIndex(x => new { x.Status, x.CreatedUtc });
        builder.HasIndex(x => new { x.StudentId, x.Status });
    }
}

internal sealed class TrackCertificateConfiguration : IEntityTypeConfiguration<TrackCertificate>
{
    public void Configure(EntityTypeBuilder<TrackCertificate> builder)
    {
        builder.Property(x => x.Title).HasMaxLength(TrackCertificate.TitleMaxLength);
        builder.Property(x => x.CredentialId).HasMaxLength(20);
        builder.Property(x => x.RevokeReason).HasMaxLength(TrackCertificate.ReasonMaxLength);
        builder.Property(x => x.SignerName).HasMaxLength(150);
        builder.Property(x => x.SignerTitle).HasMaxLength(100);
        builder.Property(x => x.Score).HasPrecision(5, 2);

        builder.HasOne<JuniorHub.Domain.People.Student>().WithMany().HasForeignKey(x => x.StudentId);
        builder.HasOne(x => x.Track).WithMany().HasForeignKey(x => x.TrackId);
        builder.HasOne<JuniorHub.Domain.Interns.Squad>().WithMany().HasForeignKey(x => x.SquadId);
        builder.HasOne<JuniorHub.Domain.Learning.Module>().WithMany().HasForeignKey(x => x.ModuleId);

        builder.HasIndex(x => x.CredentialId).IsUnique();
        builder.HasIndex(x => new { x.StudentId, x.TrackId, x.Kind });
        builder.HasIndex(x => x.Status);
    }
}
