using JuniorHub.Domain.Tracks;
using JuniorHub.Domain.Mentorship;
using JuniorHub.Domain.People;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JuniorHub.Infrastructure.Persistence.Configurations;

// M4 Mentorship (JH-DCS §4.4)

internal sealed class MentorConfiguration : IEntityTypeConfiguration<Mentor>
{
    public void Configure(EntityTypeBuilder<Mentor> builder)
    {
        builder.Property(x => x.FullName).HasMaxLength(150);
        builder.Property(x => x.Title).HasMaxLength(120);
        builder.Property(x => x.PhotoUrl).HasMaxLength(500);
        builder.Property(x => x.Rating).HasPrecision(2, 1);
        builder.Property(x => x.Languages).HasMaxLength(100);
        builder.Property(x => x.Availability).HasMaxLength(100);
        builder.Property(x => x.Bio).HasMaxLength(1000);
        builder.Property(x => x.Skills).HasMaxLength(300);
        builder.HasOne(x => x.Track).WithMany().HasForeignKey(x => x.TrackId);
    }
}

internal sealed class MentorAssignmentConfiguration : IEntityTypeConfiguration<MentorAssignment>
{
    public void Configure(EntityTypeBuilder<MentorAssignment> builder)
    {
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId);
        builder.HasOne(x => x.Mentor).WithMany().HasForeignKey(x => x.MentorId);

        builder.HasOne<Track>().WithMany().HasForeignKey(x => x.TrackId);

        // At most one open assignment per student and track (decision of 21 Oct 2026, replacing DR-03).
        builder.HasIndex(x => new { x.StudentId, x.TrackId }).IsUnique()
            .HasFilter($"[{nameof(MentorAssignment.EndedUtc)}] IS NULL");
    }
}

internal sealed class MentorChangeRequestConfiguration : IEntityTypeConfiguration<MentorChangeRequest>
{
    public void Configure(EntityTypeBuilder<MentorChangeRequest> builder)
    {
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId);
        builder.HasOne<Track>().WithMany().HasForeignKey(x => x.TrackId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Mentor>().WithMany().HasForeignKey(x => x.CurrentMentorId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Mentor>().WithMany().HasForeignKey(x => x.RequestedMentorId).OnDelete(DeleteBehavior.NoAction);
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.HasIndex(x => new { x.Status, x.CreatedUtc });
        builder.HasIndex(x => new { x.StudentId, x.Status });
    }
}

internal sealed class MentorTrackConfiguration : IEntityTypeConfiguration<MentorTrack>
{
    public void Configure(EntityTypeBuilder<MentorTrack> builder)
    {
        builder.HasOne<Mentor>().WithMany().HasForeignKey(x => x.MentorId);
        builder.HasOne(x => x.Track).WithMany().HasForeignKey(x => x.TrackId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => new { x.MentorId, x.TrackId }).IsUnique();
    }
}

internal sealed class MentorTrackRequestConfiguration : IEntityTypeConfiguration<MentorTrackRequest>
{
    public void Configure(EntityTypeBuilder<MentorTrackRequest> builder)
    {
        builder.HasOne<Mentor>().WithMany().HasForeignKey(x => x.MentorId);
        builder.HasOne<Track>().WithMany().HasForeignKey(x => x.TrackId).OnDelete(DeleteBehavior.NoAction);
        builder.Property(x => x.Note).HasMaxLength(500);
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.HasIndex(x => new { x.Status, x.CreatedUtc });
        builder.HasIndex(x => new { x.MentorId, x.Status });
    }
}

internal sealed class MentorSessionConfiguration : IEntityTypeConfiguration<MentorSession>
{
    public void Configure(EntityTypeBuilder<MentorSession> builder)
    {
        builder.HasOne(x => x.Mentor).WithMany().HasForeignKey(x => x.MentorId);
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId);
        builder.HasIndex(x => new { x.MentorId, x.StartsUtc });
        builder.HasIndex(x => new { x.StudentId, x.StartsUtc });
    }
}

internal sealed class MentorSlotConfiguration : IEntityTypeConfiguration<MentorSlot>
{
    public void Configure(EntityTypeBuilder<MentorSlot> builder)
    {
        builder.Property(x => x.StartTime).HasMaxLength(10);
        builder.HasIndex(x => new { x.MentorId, x.DayOfWeek, x.StartTime });
    }
}

internal sealed class SessionFeedbackConfiguration : IEntityTypeConfiguration<SessionFeedback>
{
    public void Configure(EntityTypeBuilder<SessionFeedback> builder)
    {
        builder.Property(x => x.Comment).HasMaxLength(1000);
        builder.HasIndex(x => x.SessionId).IsUnique();
        builder.HasIndex(x => x.MentorId);
    }
}

internal sealed class DirectMessageConfiguration : IEntityTypeConfiguration<DirectMessage>
{
    public void Configure(EntityTypeBuilder<DirectMessage> builder)
    {
        builder.Property(x => x.SenderRole).HasMaxLength(20);
        builder.Property(x => x.Text).HasMaxLength(2000);
        builder.HasIndex(x => new { x.SenderId, x.RecipientId, x.CreatedUtc });
        builder.HasIndex(x => new { x.RecipientId, x.ReadUtc });
    }
}

