using JuniorHub.Domain.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JuniorHub.Infrastructure.Persistence.Configurations;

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
