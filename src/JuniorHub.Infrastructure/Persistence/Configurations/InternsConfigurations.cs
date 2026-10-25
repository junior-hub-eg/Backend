using JuniorHub.Domain.Mentorship;
using JuniorHub.Domain.People;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JuniorHub.Infrastructure.Persistence.Configurations;

// M5 Interns (JH-DCS §4.5)

internal sealed class SquadConfiguration : IEntityTypeConfiguration<Squad>
{
    public void Configure(EntityTypeBuilder<Squad> builder)
    {
        builder.Property(x => x.Name).HasMaxLength(60);
        builder.Property(x => x.ProjectTitle).HasMaxLength(120);
        builder.Property(x => x.ProjectDescription).HasMaxLength(1000);
        builder.Property(x => x.Seats).HasMaxLength(200);

        builder.HasOne(x => x.School).WithMany().HasForeignKey(x => x.SchoolId);
        builder.HasMany(x => x.Members).WithOne(x => x.Squad).HasForeignKey(x => x.SquadId);
        builder.HasMany(x => x.Sprints).WithOne().HasForeignKey(x => x.SquadId);
        builder.HasOne<Mentor>().WithMany().HasForeignKey(x => x.MonitorId);
    }
}

internal sealed class ProjectUseCaseConfiguration : IEntityTypeConfiguration<ProjectUseCase>
{
    public void Configure(EntityTypeBuilder<ProjectUseCase> builder)
    {
        builder.Property(x => x.Title).HasMaxLength(150);
        builder.Property(x => x.Actor).HasMaxLength(80);
        builder.Property(x => x.Description).HasMaxLength(2000);
        builder.Property(x => x.Preconditions).HasMaxLength(1000);
        builder.Property(x => x.MainFlow).HasMaxLength(4000);
        builder.Property(x => x.AcceptanceCriteria).HasMaxLength(2000);
        builder.HasOne<Squad>().WithMany().HasForeignKey(x => x.SquadId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.SquadId, x.SortOrder });
    }
}

internal sealed class SquadMemberConfiguration : IEntityTypeConfiguration<SquadMember>
{
    public void Configure(EntityTypeBuilder<SquadMember> builder)
    {
        builder.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId);

        // DR-10: a student is in one current squad; past squads (left when the project was completed) are kept.
        builder.HasIndex(x => x.StudentId).IsUnique().HasFilter($"[{nameof(SquadMember.LeftUtc)}] IS NULL");
    }
}

internal sealed class SquadReviewConfiguration : IEntityTypeConfiguration<SquadReview>
{
    public void Configure(EntityTypeBuilder<SquadReview> builder)
    {
        builder.Property(x => x.Feedback).HasMaxLength(SquadReview.FeedbackMaxLength);
        builder.HasOne<Squad>().WithMany().HasForeignKey(x => x.SquadId);
        builder.HasOne<Mentor>().WithMany().HasForeignKey(x => x.MentorId);
        builder.HasIndex(x => new { x.SquadId, x.CreatedUtc });
    }
}

internal sealed class SquadWorkLinkConfiguration : IEntityTypeConfiguration<SquadWorkLink>
{
    public void Configure(EntityTypeBuilder<SquadWorkLink> builder)
    {
        builder.Property(x => x.Url).HasMaxLength(SquadWorkLink.UrlMaxLength);
        builder.HasOne<Squad>().WithMany().HasForeignKey(x => x.SquadId);
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.NoAction);

        // Any number of links per member and kind (decision of 21 Oct 2026).
        builder.HasIndex(x => new { x.SquadId, x.StudentId });
    }
}

internal sealed class SprintConfiguration : IEntityTypeConfiguration<Sprint>
{
    public void Configure(EntityTypeBuilder<Sprint> builder)
    {
        builder.Property(x => x.Name).HasMaxLength(60);
        builder.HasMany(x => x.Tasks).WithOne().HasForeignKey(x => x.SprintId);

        // DR-09: one active sprint per squad.
        builder.HasIndex(x => x.SquadId).IsUnique()
            .HasFilter($"[{nameof(Sprint.Status)}] = N'{SprintStatus.Active}'");
    }
}

internal sealed class SquadTaskConfiguration : IEntityTypeConfiguration<SquadTask>
{
    public void Configure(EntityTypeBuilder<SquadTask> builder)
    {
        builder.Property(x => x.Title).HasMaxLength(150);
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.HasOne(x => x.Assignee).WithMany().HasForeignKey(x => x.AssigneeStudentId);
    }
}

internal sealed class SquadChatMessageConfiguration : IEntityTypeConfiguration<SquadChatMessage>
{
    public void Configure(EntityTypeBuilder<SquadChatMessage> builder)
    {
        builder.Property(x => x.Body).HasMaxLength(SquadChatMessage.BodyMaxLength);
        builder.HasOne<Squad>().WithMany().HasForeignKey(x => x.SquadId);

        // Sender and recipient are a student or the monitor, so they have no foreign key.
        builder.HasIndex(x => new { x.SquadId, x.RecipientId, x.SentUtc });
        builder.HasIndex(x => new { x.SquadId, x.SenderId, x.SentUtc });
    }
}

internal sealed class SquadChatReadConfiguration : IEntityTypeConfiguration<SquadChatRead>
{
    public void Configure(EntityTypeBuilder<SquadChatRead> builder)
    {
        builder.HasOne<Squad>().WithMany().HasForeignKey(x => x.SquadId);
        builder.HasIndex(x => new { x.SquadId, x.ReaderId, x.PartnerId }).IsUnique();
    }
}
