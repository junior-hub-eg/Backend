using JuniorHub.Domain.Learning;
using JuniorHub.Domain.People;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JuniorHub.Infrastructure.Persistence.Configurations;

// M3 Learning and Try on Subject (JH-DCS §4.3)

internal sealed class ModuleConfiguration : IEntityTypeConfiguration<Module>
{
    public void Configure(EntityTypeBuilder<Module> builder)
    {
        builder.Property(x => x.Title).HasMaxLength(120);
        builder.Property(x => x.Summary).HasMaxLength(300);
        builder.Property(x => x.IconKey).HasMaxLength(40);
        builder.HasOne(x => x.Track).WithMany().HasForeignKey(x => x.TrackId);
        builder.HasMany(x => x.Lessons).WithOne(x => x.Module).HasForeignKey(x => x.ModuleId);
    }
}

internal sealed class LevelExamAttemptConfiguration : IEntityTypeConfiguration<LevelExamAttempt>
{
    public void Configure(EntityTypeBuilder<LevelExamAttempt> builder)
    {
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId);
        builder.HasOne<Module>().WithMany().HasForeignKey(x => x.ModuleId);
        builder.HasIndex(x => new { x.StudentId, x.ModuleId, x.Level });
    }
}

internal sealed class LessonConfiguration : IEntityTypeConfiguration<Lesson>
{
    public void Configure(EntityTypeBuilder<Lesson> builder)
    {
        builder.Property(x => x.Title).HasMaxLength(120);
        builder.Property(x => x.Concept).HasMaxLength(200);
        builder.Property(x => x.VideoUrl).HasMaxLength(500);
        builder.Property(x => x.TryItStarterCode).HasMaxLength(4000);
        builder.Property(x => x.TryItExpectedOutput).HasMaxLength(500);

        builder.HasMany(x => x.Questions).WithOne().HasForeignKey(x => x.LessonId);
        builder.HasMany(x => x.Links).WithOne().HasForeignKey(x => x.LessonId);
    }
}

internal sealed class LessonQuestionConfiguration : IEntityTypeConfiguration<LessonQuestion>
{
    public void Configure(EntityTypeBuilder<LessonQuestion> builder)
    {
        builder.Property(x => x.Prompt).HasMaxLength(500);
        builder.Property(x => x.HelpIfWrong).HasMaxLength(400);
    }
}

internal sealed class LessonProgressConfiguration : IEntityTypeConfiguration<LessonProgress>
{
    public void Configure(EntityTypeBuilder<LessonProgress> builder)
    {
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId);
        builder.HasOne(x => x.Lesson).WithMany().HasForeignKey(x => x.LessonId);
        builder.HasIndex(x => new { x.StudentId, x.LessonId }).IsUnique();
    }
}

internal sealed class SchoolLessonConfiguration : IEntityTypeConfiguration<SchoolLesson>
{
    public void Configure(EntityTypeBuilder<SchoolLesson> builder)
    {
        builder.Property(x => x.Unit).HasMaxLength(80);
        builder.Property(x => x.Title).HasMaxLength(120);
    }
}

internal sealed class LessonLinkConfiguration : IEntityTypeConfiguration<LessonLink>
{
    public void Configure(EntityTypeBuilder<LessonLink> builder)
    {
        builder.Property(x => x.CardHeadline).HasMaxLength(80);
        builder.Property(x => x.SchoolExample).HasMaxLength(200);
        builder.Property(x => x.BridgeText).HasMaxLength(300);

        builder.HasOne(x => x.SchoolLesson).WithMany().HasForeignKey(x => x.SchoolLessonId);
        builder.HasOne(x => x.Badge).WithMany().HasForeignKey(x => x.BadgeId);
        builder.HasIndex(x => new { x.LessonId, x.SchoolLessonId }).IsUnique();
    }
}

internal sealed class BadgeConfiguration : IEntityTypeConfiguration<Badge>
{
    public void Configure(EntityTypeBuilder<Badge> builder)
    {
        builder.Property(x => x.Code).HasMaxLength(40);
        builder.Property(x => x.Name).HasMaxLength(Badge.NameMaxLength);
        builder.Property(x => x.IconKey).HasMaxLength(Badge.IconKeyMaxLength);
        builder.Property(x => x.Description).HasMaxLength(Badge.DescriptionMaxLength);
        // Existing badges stay active when the column is added; "true" is the sentinel so an inactive badge is still saved.
        builder.Property(x => x.IsActive).HasDefaultValue(true).HasSentinel(true);
        builder.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class XpRuleConfiguration : IEntityTypeConfiguration<XpRule>
{
    public void Configure(EntityTypeBuilder<XpRule> builder)
    {
        builder.HasIndex(x => x.Reason).IsUnique();
    }
}

internal sealed class StudentBadgeConfiguration : IEntityTypeConfiguration<StudentBadge>
{
    public void Configure(EntityTypeBuilder<StudentBadge> builder)
    {
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId);
        builder.HasOne(x => x.Badge).WithMany().HasForeignKey(x => x.BadgeId);
        builder.HasIndex(x => new { x.StudentId, x.BadgeId }).IsUnique();
    }
}

internal sealed class XpTransactionConfiguration : IEntityTypeConfiguration<XpTransaction>
{
    public void Configure(EntityTypeBuilder<XpTransaction> builder)
    {
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId);

        // DR-04: each XP award happens once.
        builder.HasIndex(x => new { x.StudentId, x.Reason, x.SourceId }).IsUnique();
    }
}
