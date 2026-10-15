using JuniorHub.Domain.Activity;
using JuniorHub.Domain.People;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JuniorHub.Infrastructure.Persistence.Configurations;

// M7 Activity (JH-DCS §4.7)

internal sealed class ActivityEventConfiguration : IEntityTypeConfiguration<ActivityEvent>
{
    public void Configure(EntityTypeBuilder<ActivityEvent> builder)
    {
        builder.Property(x => x.Text).HasMaxLength(200);
        builder.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId);
        builder.HasOne<School>().WithMany().HasForeignKey(x => x.SchoolId);

        // The parent view reads one student's latest events; the school view reads the school's.
        builder.HasIndex(x => new { x.StudentId, x.CreatedUtc });
        builder.HasIndex(x => new { x.SchoolId, x.CreatedUtc });
    }
}
