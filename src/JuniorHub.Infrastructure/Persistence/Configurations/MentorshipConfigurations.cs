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

        // DR-03: at most one open assignment per student.
        builder.HasIndex(x => x.StudentId).IsUnique()
            .HasFilter($"[{nameof(MentorAssignment.EndedUtc)}] IS NULL");
    }
}
