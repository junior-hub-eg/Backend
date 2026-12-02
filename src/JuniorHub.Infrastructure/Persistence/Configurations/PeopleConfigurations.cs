using JuniorHub.Domain.People;
using JuniorHub.Domain.Tracks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JuniorHub.Infrastructure.Persistence.Configurations;

// M1 School and people (JH-DCS §4.1)

internal sealed class SchoolConfiguration : IEntityTypeConfiguration<School>
{
    public void Configure(EntityTypeBuilder<School> builder)
    {
        builder.Property(x => x.Name).HasMaxLength(150);
        builder.Property(x => x.City).HasMaxLength(80);
    }
}

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.Property(x => x.Email).HasMaxLength(256);
        builder.Property(x => x.FullName).HasMaxLength(150);
        builder.Property(x => x.Phone).HasMaxLength(20);

        // DR-01
        builder.HasIndex(x => x.Email).IsUnique();
    }
}

internal sealed class StudentConfiguration : IEntityTypeConfiguration<Student>
{
    public void Configure(EntityTypeBuilder<Student> builder)
    {
        builder.Property(x => x.ClassName).HasMaxLength(10);
        builder.Property(x => x.PhotoUrl).HasMaxLength(500);
        builder.Property(x => x.GithubUsername).HasMaxLength(Student.GithubUsernameMaxLength);
        builder.Property(x => x.PortfolioSlug).HasMaxLength(Student.PortfolioSlugLength);
        builder.HasIndex(x => x.PortfolioSlug).IsUnique().HasFilter($"[{nameof(Student.PortfolioSlug)}] IS NOT NULL");
        builder.Property(x => x.FigmaEmail).HasMaxLength(Student.FigmaEmailMaxLength);

        // Student.Id is the same value as User.Id.
        builder.HasOne(x => x.User).WithOne().HasForeignKey<Student>(x => x.Id);
        builder.HasOne(x => x.School).WithMany().HasForeignKey(x => x.SchoolId);
        builder.HasOne(x => x.ActiveTrack).WithMany().HasForeignKey(x => x.ActiveTrackId);

        // BR-15: the only identifier sent to the AI service.
        builder.HasIndex(x => x.StudentRef).IsUnique();
    }
}

/// <summary>A school teacher (23 Oct 2026); Teacher.Id is the same value as User.Id.</summary>
internal sealed class TeacherConfiguration : IEntityTypeConfiguration<Teacher>
{
    public void Configure(EntityTypeBuilder<Teacher> builder)
    {
        builder.Property(x => x.Subjects).HasMaxLength(100);
        builder.Property(x => x.Grades).HasMaxLength(40);
        builder.HasOne(x => x.User).WithOne().HasForeignKey<Teacher>(x => x.Id);
        builder.HasOne(x => x.School).WithMany().HasForeignKey(x => x.SchoolId);
    }
}

internal sealed class ActivationInviteConfiguration : IEntityTypeConfiguration<ActivationInvite>
{
    public void Configure(EntityTypeBuilder<ActivationInvite> builder)
    {
        builder.Property(x => x.Code).HasMaxLength(ActivationInvite.CodeLength);
        builder.Property(x => x.LinkToken).HasMaxLength(100);
        builder.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId);
        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasIndex(x => x.LinkToken).IsUnique();
    }
}

internal sealed class ParentConfiguration : IEntityTypeConfiguration<Parent>
{
    public void Configure(EntityTypeBuilder<Parent> builder)
    {
        builder.Property(x => x.FullName).HasMaxLength(150);
        builder.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId);
    }
}

/// <summary>System Settings (23 Oct 2026): one row.</summary>
internal sealed class PlatformSettingsConfiguration : IEntityTypeConfiguration<Domain.Platform.PlatformSettings>
{
    public void Configure(EntityTypeBuilder<Domain.Platform.PlatformSettings> builder)
    {
        builder.Property(x => x.PlatformName).HasMaxLength(80);
        builder.Property(x => x.SupportEmail).HasMaxLength(256);
        builder.Property(x => x.TimeZone).HasMaxLength(60);
    }
}

internal sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.Property(x => x.Name).HasMaxLength(100);
        builder.Property(x => x.Description).HasMaxLength(300);
        builder.HasIndex(x => x.Name).IsUnique();
    }
}

internal sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.Property(x => x.Area).HasMaxLength(60);
        builder.HasIndex(x => new { x.RoleId, x.Area }).IsUnique();
    }
}

