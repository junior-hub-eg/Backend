
using JuniorHub.Domain.Administration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JuniorHub.Infrastructure.Persistence.Configurations;

internal sealed class AnnouncementConfiguration
    : IEntityTypeConfiguration<Announcement>
{
    public void Configure(EntityTypeBuilder<Announcement> builder)
    {
        builder.ToTable("Announcements");

        builder.Property(x => x.Title)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.Body)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        builder.HasIndex(x => new
        {
            x.IsPublished,
            x.PublishFromUtc,
            x.PublishUntilUtc
        });

        builder.HasIndex(x => x.CreatedUtc);
    }
}

internal sealed class SquadChangeRequestConfiguration
    : IEntityTypeConfiguration<SquadChangeRequest>
{
    public void Configure(EntityTypeBuilder<SquadChangeRequest> builder)
    {
        builder.ToTable("SquadChangeRequests");

        builder.Property(x => x.Status)
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.Reason)
            .HasMaxLength(2000);

        builder.Property(x => x.ReviewNote)
            .HasMaxLength(2000);

        builder.HasIndex(x => new { x.StudentId, x.Status });
        builder.HasIndex(x => new { x.Status, x.CreatedUtc });
    }
}

internal sealed class MentorTrackRequestConfiguration
    : IEntityTypeConfiguration<MentorTrackRequest>
{
    public void Configure(EntityTypeBuilder<MentorTrackRequest> builder)
    {
        builder.ToTable("MentorTrackRequests");

        builder.Property(x => x.Status)
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.Reason)
            .HasMaxLength(2000);

        builder.Property(x => x.ReviewNote)
            .HasMaxLength(2000);

        builder.HasIndex(x => new { x.MentorId, x.Status });
        builder.HasIndex(x => new { x.Status, x.CreatedUtc });
    }
}

internal sealed class ProjectUserCaseConfiguration
    : IEntityTypeConfiguration<ProjectUserCase>
{
    public void Configure(EntityTypeBuilder<ProjectUserCase> builder)
    {
        builder.ToTable("ProjectUserCases");

        builder.Property(x => x.Title)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.Description)
            .HasMaxLength(4000)
            .IsRequired();

        builder.Property(x => x.Actor)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.Preconditions)
            .HasMaxLength(4000);

        builder.Property(x => x.Steps)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        builder.Property(x => x.ExpectedResult)
            .HasMaxLength(4000)
            .IsRequired();

        builder.Property(x => x.Status)
            .HasMaxLength(20)
            .IsRequired();

        builder.HasIndex(x => new { x.SquadId, x.Status });
    }
}

internal sealed class MentorTrackAssignmentConfiguration
    : IEntityTypeConfiguration<MentorTrackAssignment>
{
    public void Configure(EntityTypeBuilder<MentorTrackAssignment> builder)
    {
        builder.ToTable("MentorTrackAssignments");

        builder.HasIndex(x => new { x.MentorId, x.TrackId })
            .IsUnique();

        builder.HasIndex(x => x.TrackId);
    }
}
