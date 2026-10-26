using JuniorHub.Domain.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JuniorHub.Infrastructure.Persistence.Configurations;

internal sealed class AnnouncementConfiguration : IEntityTypeConfiguration<Announcement>
{
    public void Configure(EntityTypeBuilder<Announcement> builder)
    {
        builder.Property(x => x.Title).HasMaxLength(150);
        builder.Property(x => x.Body).HasMaxLength(4000);
        builder.HasOne<JuniorHub.Domain.Tracks.Track>().WithMany().HasForeignKey(x => x.TrackId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(x => new { x.Audience, x.CreatedUtc });
    }
}

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.Property(x => x.Link).HasMaxLength(300);
        builder.Property(x => x.ExtraText).HasMaxLength(1000);
        builder.Property(x => x.TextAr).HasMaxLength(1000);
        builder.Property(x => x.TextEn).HasMaxLength(1000);
        builder.HasIndex(x => new { x.RecipientId, x.CreatedUtc });
        builder.HasIndex(x => new { x.RecipientId, x.ReadUtc });
    }
}

// Security and audit log of the admin pages (26 Oct 2026). No foreign keys: the log outlives the accounts it names.
internal sealed class AdminAuditEntryConfiguration : IEntityTypeConfiguration<AdminAuditEntry>
{
    public void Configure(EntityTypeBuilder<AdminAuditEntry> builder)
    {
        builder.ToTable("AdminAuditEntries");
        builder.Property(x => x.ActorName).HasMaxLength(200);
        builder.Property(x => x.ActorRole).HasMaxLength(30);
        builder.Property(x => x.Action).HasMaxLength(300);
        builder.Property(x => x.Module).HasMaxLength(50);
        builder.Property(x => x.Summary).HasMaxLength(500);
        builder.Property(x => x.Ip).HasMaxLength(64);
        builder.Property(x => x.UserAgent).HasMaxLength(400);
        builder.HasIndex(x => x.CreatedUtc);
        builder.HasIndex(x => new { x.Module, x.CreatedUtc });
        builder.HasIndex(x => new { x.Severity, x.CreatedUtc });
        builder.HasIndex(x => new { x.ActorId, x.CreatedUtc });
    }
}

internal sealed class LoginAttemptConfiguration : IEntityTypeConfiguration<LoginAttempt>
{
    public void Configure(EntityTypeBuilder<LoginAttempt> builder)
    {
        builder.ToTable("LoginAttempts");
        builder.Property(x => x.Email).HasMaxLength(256);
        builder.Property(x => x.Role).HasMaxLength(30);
        builder.Property(x => x.FailureReason).HasMaxLength(60);
        builder.Property(x => x.Ip).HasMaxLength(64);
        builder.Property(x => x.UserAgent).HasMaxLength(400);
        builder.HasIndex(x => x.CreatedUtc);
        builder.HasIndex(x => new { x.Succeeded, x.CreatedUtc });
        builder.HasIndex(x => new { x.UserId, x.CreatedUtc });
    }
}

internal sealed class ReportScheduleConfiguration : IEntityTypeConfiguration<ReportSchedule>
{
    public void Configure(EntityTypeBuilder<ReportSchedule> builder)
    {
        builder.Property(x => x.Language).HasMaxLength(2);
        builder.HasOne<JuniorHub.Domain.People.User>().WithMany().HasForeignKey(x => x.UserId);
        builder.HasIndex(x => x.UserId).IsUnique();
        builder.HasIndex(x => x.Enabled);
    }
}
