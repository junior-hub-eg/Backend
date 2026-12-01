using JuniorHub.Domain.People;
using JuniorHub.Domain.Teaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JuniorHub.Infrastructure.Persistence.Configurations;

// Teaching (23 Oct 2026): classes, join requests, assignments, the weekly plan and students' questions.

internal sealed class SchoolClassConfiguration : IEntityTypeConfiguration<SchoolClass>
{
    public void Configure(EntityTypeBuilder<SchoolClass> builder)
    {
        builder.Property(x => x.Name).HasMaxLength(10);
        builder.Property(x => x.JoinCode).HasMaxLength(6);
        builder.HasIndex(x => new { x.SchoolId, x.Grade, x.Name }).IsUnique();
        builder.HasIndex(x => x.JoinCode).IsUnique();
        builder.HasOne<School>().WithMany().HasForeignKey(x => x.SchoolId);
    }
}

internal sealed class ClassMembershipConfiguration : IEntityTypeConfiguration<ClassMembership>
{
    public void Configure(EntityTypeBuilder<ClassMembership> builder)
    {
        builder.HasIndex(x => new { x.ClassId, x.StudentId }).IsUnique();
        builder.HasOne<SchoolClass>().WithMany().HasForeignKey(x => x.ClassId);
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId);
    }
}

internal sealed class AssignmentConfiguration : IEntityTypeConfiguration<Assignment>
{
    public void Configure(EntityTypeBuilder<Assignment> builder)
    {
        builder.Property(x => x.Title).HasMaxLength(150);
        builder.Property(x => x.Instructions).HasMaxLength(4000);
        builder.HasIndex(x => x.ClassId);
        builder.HasOne<SchoolClass>().WithMany().HasForeignKey(x => x.ClassId);
        builder.HasOne<Teacher>().WithMany().HasForeignKey(x => x.TeacherId);
    }
}

internal sealed class AssignmentSubmissionConfiguration : IEntityTypeConfiguration<AssignmentSubmission>
{
    public void Configure(EntityTypeBuilder<AssignmentSubmission> builder)
    {
        builder.Property(x => x.Answer).HasMaxLength(4000);
        builder.Property(x => x.Feedback).HasMaxLength(2000);
        builder.Property(x => x.Score).HasPrecision(7, 2);
        builder.HasIndex(x => new { x.AssignmentId, x.StudentId }).IsUnique();
        builder.HasOne<Assignment>().WithMany().HasForeignKey(x => x.AssignmentId);
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId);
    }
}

internal sealed class LessonPlanItemConfiguration : IEntityTypeConfiguration<LessonPlanItem>
{
    public void Configure(EntityTypeBuilder<LessonPlanItem> builder)
    {
        builder.Property(x => x.Title).HasMaxLength(150);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.HasIndex(x => new { x.ClassId, x.WeekStart });
        builder.HasOne<SchoolClass>().WithMany().HasForeignKey(x => x.ClassId);
        builder.HasOne<Teacher>().WithMany().HasForeignKey(x => x.TeacherId);
    }
}

internal sealed class StudentQuestionConfiguration : IEntityTypeConfiguration<StudentQuestion>
{
    public void Configure(EntityTypeBuilder<StudentQuestion> builder)
    {
        builder.Property(x => x.Text).HasMaxLength(1000);
        builder.Property(x => x.Answer).HasMaxLength(2000);
        builder.HasIndex(x => x.ClassId);
        builder.HasOne<SchoolClass>().WithMany().HasForeignKey(x => x.ClassId);
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId);
        builder.HasOne<Teacher>().WithMany().HasForeignKey(x => x.AnsweredById);
    }
}

internal sealed class CurriculumUnitConfiguration : IEntityTypeConfiguration<CurriculumUnit>
{
    public void Configure(EntityTypeBuilder<CurriculumUnit> builder)
    {
        builder.Property(x => x.Subject).HasMaxLength(50);
        builder.Property(x => x.TitleAr).HasMaxLength(200);
        builder.Property(x => x.TitleEn).HasMaxLength(200);
        builder.Property(x => x.DescriptionAr).HasMaxLength(1000);
        builder.Property(x => x.DescriptionEn).HasMaxLength(1000);
        builder.Property(x => x.Status).HasMaxLength(30);
        builder.HasIndex(x => new { x.Subject, x.Grade, x.OrderIndex });
    }
}

internal sealed class CurriculumLessonConfiguration : IEntityTypeConfiguration<CurriculumLesson>
{
    public void Configure(EntityTypeBuilder<CurriculumLesson> builder)
    {
        builder.Property(x => x.TitleAr).HasMaxLength(200);
        builder.Property(x => x.TitleEn).HasMaxLength(200);
        builder.Property(x => x.SummaryAr).HasMaxLength(1000);
        builder.Property(x => x.SummaryEn).HasMaxLength(1000);
        builder.Property(x => x.Status).HasMaxLength(30);
        builder.Property(x => x.VideoUrl).HasMaxLength(500);
        builder.HasIndex(x => new { x.UnitId, x.OrderIndex });
    }
}

internal sealed class CurriculumProblemConfiguration : IEntityTypeConfiguration<CurriculumProblem>
{
    public void Configure(EntityTypeBuilder<CurriculumProblem> builder)
    {
        builder.Property(x => x.TitleAr).HasMaxLength(200);
        builder.Property(x => x.TitleEn).HasMaxLength(200);
        builder.Property(x => x.StatementAr).HasMaxLength(4000);
        builder.Property(x => x.StatementEn).HasMaxLength(4000);
        builder.Property(x => x.Difficulty).HasMaxLength(30);
        builder.Property(x => x.Topic).HasMaxLength(100);
        builder.Property(x => x.Answer).HasMaxLength(500);
        builder.Property(x => x.SimulationType).HasMaxLength(50);
        builder.HasIndex(x => new { x.LessonId, x.OrderIndex });
    }
}

internal sealed class StudentProblemAttemptConfiguration : IEntityTypeConfiguration<StudentProblemAttempt>
{
    public void Configure(EntityTypeBuilder<StudentProblemAttempt> builder)
    {
        builder.HasIndex(x => new { x.StudentId, x.ProblemId });
    }
}


// Review notes of 25 Oct 2026: track video ↔ subject, grammar coach.

internal sealed class VideoSubjectLinkConfiguration : IEntityTypeConfiguration<VideoSubjectLink>
{
    public void Configure(EntityTypeBuilder<VideoSubjectLink> builder)
    {
        builder.Property(x => x.LinkTitle).HasMaxLength(200);
        builder.Property(x => x.LinkText).HasMaxLength(1000);
        builder.Property(x => x.SummaryJson).HasMaxLength(2000);
        builder.HasOne<Teacher>().WithMany().HasForeignKey(x => x.TeacherId);
        builder.HasOne<JuniorHub.Domain.Tracks.TrackVideo>().WithMany().HasForeignKey(x => x.TrackVideoId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => new { x.SchoolId, x.Grade, x.CreatedUtc });
        builder.HasIndex(x => x.TeacherId);
    }
}

internal sealed class VideoLinkCheckConfiguration : IEntityTypeConfiguration<VideoLinkCheck>
{
    public void Configure(EntityTypeBuilder<VideoLinkCheck> builder)
    {
        builder.Property(x => x.AnswersJson).HasMaxLength(200);
        builder.HasOne<VideoSubjectLink>().WithMany().HasForeignKey(x => x.LinkId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => new { x.LinkId, x.StudentId }).IsUnique();
    }
}

internal sealed class ConceptVideoConfiguration : IEntityTypeConfiguration<ConceptVideo>
{
    public void Configure(EntityTypeBuilder<ConceptVideo> builder)
    {
        builder.Property(x => x.Key).HasMaxLength(40);
        builder.Property(x => x.Title).HasMaxLength(120);
        builder.Property(x => x.VideoUrl).HasMaxLength(500);
        builder.Property(x => x.SummaryArJson).HasMaxLength(2000);
        builder.Property(x => x.SummaryEnJson).HasMaxLength(2000);
        builder.HasIndex(x => x.Key).IsUnique();
    }
}

internal sealed class ConceptLessonConfiguration : IEntityTypeConfiguration<ConceptLesson>
{
    public void Configure(EntityTypeBuilder<ConceptLesson> builder)
    {
        builder.Property(x => x.Language).HasMaxLength(2);
        builder.Property(x => x.SummaryJson).HasMaxLength(2000);
        builder.Property(x => x.LinkText).HasMaxLength(1000);
        builder.HasOne<Teacher>().WithMany().HasForeignKey(x => x.TeacherId);
        builder.HasOne<ConceptVideo>().WithMany().HasForeignKey(x => x.ConceptVideoId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => new { x.TeacherId, x.CreatedUtc });
    }
}

internal sealed class ConceptLessonClassConfiguration : IEntityTypeConfiguration<ConceptLessonClass>
{
    public void Configure(EntityTypeBuilder<ConceptLessonClass> builder)
    {
        builder.HasOne<ConceptLesson>().WithMany().HasForeignKey(x => x.LessonId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<SchoolClass>().WithMany().HasForeignKey(x => x.ClassId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => new { x.LessonId, x.ClassId }).IsUnique();
        builder.HasIndex(x => x.ClassId);
    }
}

internal sealed class ConceptLessonCheckConfiguration : IEntityTypeConfiguration<ConceptLessonCheck>
{
    public void Configure(EntityTypeBuilder<ConceptLessonCheck> builder)
    {
        builder.Property(x => x.AnswersJson).HasMaxLength(200);
        builder.HasOne<ConceptLesson>().WithMany().HasForeignKey(x => x.LessonId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => new { x.LessonId, x.StudentId }).IsUnique();
    }
}

internal sealed class GrammarPassageConfiguration : IEntityTypeConfiguration<GrammarPassage>
{
    public void Configure(EntityTypeBuilder<GrammarPassage> builder)
    {
        builder.Property(x => x.Title).HasMaxLength(150);
        builder.Property(x => x.SourceText).HasMaxLength(3000);
        builder.HasIndex(x => x.OwnerId);
        builder.HasIndex(x => new { x.SchoolId, x.Grade, x.IsPublished });
    }
}

internal sealed class GrammarProgressConfiguration : IEntityTypeConfiguration<GrammarProgress>
{
    public void Configure(EntityTypeBuilder<GrammarProgress> builder)
    {
        builder.ToTable("GrammarProgress");
        builder.Property(x => x.TopicKey).HasMaxLength(30);
        builder.Property(x => x.Status).HasMaxLength(20);
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId);
        builder.HasIndex(x => new { x.StudentId, x.TopicKey }).IsUnique();
    }
}

internal sealed class GrammarExerciseConfiguration : IEntityTypeConfiguration<GrammarExercise>
{
    public void Configure(EntityTypeBuilder<GrammarExercise> builder)
    {
        builder.Property(x => x.TopicKey).HasMaxLength(30);
        builder.Property(x => x.Kind).HasMaxLength(20);
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId);
        builder.HasIndex(x => new { x.StudentId, x.CreatedUtc });
    }
}

internal sealed class GrammarTopicEntryConfiguration : IEntityTypeConfiguration<GrammarTopicEntry>
{
    public void Configure(EntityTypeBuilder<GrammarTopicEntry> builder)
    {
        builder.ToTable("GrammarTopics");
        builder.Property(x => x.Key).HasMaxLength(30);
        builder.Property(x => x.TitleAr).HasMaxLength(80);
        builder.Property(x => x.TitleEn).HasMaxLength(80);
        builder.Property(x => x.DescriptionAr).HasMaxLength(300);
        builder.Property(x => x.Roles).HasMaxLength(400);
        builder.Property(x => x.VideoUrl).HasMaxLength(500);
        builder.Property(x => x.NotesJson).HasMaxLength(2000);
        builder.HasIndex(x => x.Key).IsUnique();
    }
}

internal sealed class GrammarCorrectionConfiguration : IEntityTypeConfiguration<GrammarCorrection>
{
    public void Configure(EntityTypeBuilder<GrammarCorrection> builder)
    {
        builder.Property(x => x.Sentence).HasMaxLength(400);
        builder.Property(x => x.Word).HasMaxLength(60);
        builder.Property(x => x.AiRole).HasMaxLength(60);
        builder.Property(x => x.TeacherRole).HasMaxLength(60);
        builder.Property(x => x.Note).HasMaxLength(300);
        builder.HasOne<GrammarPassage>().WithMany().HasForeignKey(x => x.PassageId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.CreatedUtc);
    }
}

internal sealed class ClassChannelMessageConfiguration : IEntityTypeConfiguration<ClassChannelMessage>
{
    public void Configure(EntityTypeBuilder<ClassChannelMessage> builder)
    {
        builder.Property(x => x.SenderRole).HasMaxLength(20);
        builder.Property(x => x.Text).HasMaxLength(2000);
        builder.HasOne<SchoolClass>().WithMany().HasForeignKey(x => x.ClassId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.ClassId, x.CreatedUtc });
    }
}

internal sealed class TeacherEventConfiguration : IEntityTypeConfiguration<TeacherEvent>
{
    public void Configure(EntityTypeBuilder<TeacherEvent> builder)
    {
        builder.Property(x => x.Kind).HasMaxLength(20);
        builder.Property(x => x.Title).HasMaxLength(150);
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.Location).HasMaxLength(200);
        builder.HasOne<Teacher>().WithMany().HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.TeacherId, x.StartUtc });
        builder.HasIndex(x => new { x.ClassId, x.StartUtc });
    }
}

internal sealed class TeacherSettingsConfiguration : IEntityTypeConfiguration<TeacherSettings>
{
    public void Configure(EntityTypeBuilder<TeacherSettings> builder)
    {
        builder.ToTable("TeacherSettings");
        builder.Property(x => x.BookingSlug).HasMaxLength(40);
        builder.Property(x => x.OfficeLocation).HasMaxLength(200);
        builder.HasOne<Teacher>().WithOne().HasForeignKey<TeacherSettings>(x => x.Id).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.BookingSlug).IsUnique();
    }
}

internal sealed class StudentNudgeConfiguration : IEntityTypeConfiguration<StudentNudge>
{
    public void Configure(EntityTypeBuilder<StudentNudge> builder)
    {
        builder.Property(x => x.Kind).HasMaxLength(20);
        builder.Property(x => x.Text).HasMaxLength(500);
        builder.HasOne<Teacher>().WithMany().HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.TeacherId, x.CreatedUtc });
        builder.HasIndex(x => x.StudentId);
    }
}
