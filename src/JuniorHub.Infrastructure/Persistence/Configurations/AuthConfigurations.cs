using JuniorHub.Domain.People;
using JuniorHub.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JuniorHub.Infrastructure.Persistence.Configurations;

// Technical tables of the Infrastructure layer, not part of JH-DCS.

internal sealed class StoredRefreshTokenConfiguration : IEntityTypeConfiguration<StoredRefreshToken>
{
    public void Configure(EntityTypeBuilder<StoredRefreshToken> builder)
    {
        builder.ToTable("RefreshTokens");
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.TokenHash).HasMaxLength(64);
        builder.HasIndex(x => x.TokenHash).IsUnique();
        builder.HasIndex(x => new { x.UserId, x.RevokedUtc, x.ExpiresUtc });
        builder.Property(x => x.CreatedByIp).HasMaxLength(64);
        builder.Property(x => x.UserAgent).HasMaxLength(400);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
    }
}

internal sealed class StoredOneTimeCodeConfiguration : IEntityTypeConfiguration<StoredOneTimeCode>
{
    public void Configure(EntityTypeBuilder<StoredOneTimeCode> builder)
    {
        builder.ToTable("OneTimeCodes");
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.SecretHash).HasMaxLength(64);
        builder.HasIndex(x => new { x.UserId, x.Kind });
        builder.HasIndex(x => x.SecretHash);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
    }
}
