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
        builder.Property(x => x.RiskReasons).HasMaxLength(200);
        builder.Property(x => x.DemoVideoUrl).HasMaxLength(Squad.DemoVideoUrlMaxLength);
        builder.Property(x => x.Goals).HasMaxLength(2000);
        builder.Property(x => x.TechStack).HasMaxLength(300);

        builder.HasOne(x => x.School).WithMany().HasForeignKey(x => x.SchoolId);
        builder.HasMany(x => x.Members).WithOne(x => x.Squad).HasForeignKey(x => x.SquadId);
        builder.HasMany(x => x.Sprints).WithOne().HasForeignKey(x => x.SquadId);
        builder.HasOne<Mentor>().WithMany().HasForeignKey(x => x.MonitorId);
        // A project in use cannot be deleted (the admin is told so).
        builder.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId);
    }
}

internal sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder.Property(x => x.Title).HasMaxLength(Project.TitleMaxLength);
        builder.Property(x => x.Description).HasMaxLength(Project.DescriptionMaxLength);
        builder.Property(x => x.LogoUrl).HasMaxLength(Project.LogoMaxLength);
        builder.Property(x => x.Seats).HasMaxLength(200);
        builder.Ignore(x => x.TeamSize);
        builder.Property(x => x.Problem).HasMaxLength(Project.TextMaxLength);
        builder.Property(x => x.Goals).HasMaxLength(Project.TextMaxLength);
        builder.Property(x => x.TargetUsers).HasMaxLength(Project.TextMaxLength);
        builder.Property(x => x.UseCases).HasMaxLength(Project.ListMaxLength);
        builder.Property(x => x.Requirements).HasMaxLength(Project.ListMaxLength);
        builder.Property(x => x.Deliverables).HasMaxLength(Project.TextMaxLength);
        builder.Property(x => x.AcceptanceCriteria).HasMaxLength(Project.TextMaxLength);
        builder.Property(x => x.RequiredLinks).HasMaxLength(500);
        builder.HasIndex(x => x.Level);
        builder.HasMany(x => x.Links).WithOne().HasForeignKey(x => x.ProjectId);
    }
}

internal sealed class ProjectLinkConfiguration : IEntityTypeConfiguration<ProjectLink>
{
    public void Configure(EntityTypeBuilder<ProjectLink> builder)
    {
        builder.Property(x => x.Label).HasMaxLength(ProjectLink.LabelMaxLength);
        builder.Property(x => x.Url).HasMaxLength(ProjectLink.UrlMaxLength);
        builder.HasIndex(x => new { x.ProjectId, x.SortOrder });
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
        builder.Property(x => x.AverageScore).HasPrecision(3, 1);
    }
}

internal sealed class SquadWorkLinkConfiguration : IEntityTypeConfiguration<SquadWorkLink>
{
    public void Configure(EntityTypeBuilder<SquadWorkLink> builder)
    {
        builder.Property(x => x.AccessNote).HasMaxLength(SquadWorkLink.AccessNoteMaxLength);
        builder.Property(x => x.Url).HasMaxLength(SquadWorkLink.UrlMaxLength);
        builder.HasOne<Squad>().WithMany().HasForeignKey(x => x.SquadId);
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.NoAction);

        // Any number of links per member and kind (decision of 21 Oct 2026).
        builder.HasIndex(x => new { x.SquadId, x.StudentId });
    }
}

internal sealed class LeaveRequestConfiguration : IEntityTypeConfiguration<LeaveRequest>
{
    public void Configure(EntityTypeBuilder<LeaveRequest> builder)
    {
        builder.Property(x => x.Reason).HasMaxLength(LeaveRequest.ReasonMaxLength);
        builder.Property(x => x.DecisionNote).HasMaxLength(LeaveRequest.NoteMaxLength);
        builder.Ignore(x => x.Days);
        builder.HasOne<Squad>().WithMany().HasForeignKey(x => x.SquadId);
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => new { x.StudentId, x.StartDate });
        builder.HasIndex(x => new { x.SquadId, x.Status });
    }
}

internal sealed class PeerReviewConfiguration : IEntityTypeConfiguration<PeerReview>
{
    public void Configure(EntityTypeBuilder<PeerReview> builder)
    {
        builder.Property(x => x.Comment).HasMaxLength(PeerReview.CommentMaxLength);
        builder.HasOne<Squad>().WithMany().HasForeignKey(x => x.SquadId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.ReviewerId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.RevieweeId).OnDelete(DeleteBehavior.NoAction);
        // One evaluation per reviewer and teammate in a squad; a change updates it.
        builder.HasIndex(x => new { x.SquadId, x.ReviewerId, x.RevieweeId }).IsUnique();
        builder.HasIndex(x => new { x.SquadId, x.RevieweeId });
    }
}

internal sealed class ProjectActivityConfiguration : IEntityTypeConfiguration<ProjectActivity>
{
    public void Configure(EntityTypeBuilder<ProjectActivity> builder)
    {
        builder.Property(x => x.ExternalId).HasMaxLength(ProjectActivity.ExternalIdMaxLength);
        builder.Property(x => x.Title).HasMaxLength(ProjectActivity.TitleMaxLength);
        builder.Property(x => x.Url).HasMaxLength(ProjectActivity.UrlMaxLength);
        builder.Property(x => x.Actor).HasMaxLength(ProjectActivity.ActorMaxLength);
        builder.HasOne<Squad>().WithMany().HasForeignKey(x => x.SquadId);
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.NoAction);

        // A webhook sent again counts once.
        builder.HasIndex(x => new { x.SquadId, x.Source, x.ExternalId }).IsUnique();
        builder.HasIndex(x => new { x.SquadId, x.CreatedUtc });
        builder.HasIndex(x => new { x.StudentId, x.CreatedUtc });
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
        builder.Property(x => x.EvidenceUrl).HasMaxLength(SquadTask.EvidenceUrlMaxLength);
        builder.Property(x => x.EvidenceImagePath).HasMaxLength(300);
        builder.Property(x => x.ReturnComment).HasMaxLength(SquadTask.ReturnCommentMaxLength);
        builder.Property(x => x.BlockedReason).HasMaxLength(SquadTask.BlockedReasonMaxLength);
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

// The mentor area (design of 26 Oct 2026)

internal sealed class StudentReviewConfiguration : IEntityTypeConfiguration<StudentReview>
{
    public void Configure(EntityTypeBuilder<StudentReview> builder)
    {
        builder.Property(x => x.Strengths).HasMaxLength(StudentReview.TextMaxLength);
        builder.Property(x => x.ToImprove).HasMaxLength(StudentReview.TextMaxLength);
        builder.HasOne<Squad>().WithMany().HasForeignKey(x => x.SquadId);
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId);
        builder.HasOne<Mentor>().WithMany().HasForeignKey(x => x.MentorId);
        builder.Ignore(x => x.Scores);
        builder.Ignore(x => x.HasAllScores);
        builder.Ignore(x => x.Overall);
        builder.HasIndex(x => new { x.SquadId, x.Round, x.StudentId }).IsUnique();
        builder.HasIndex(x => new { x.MentorId, x.UpdatedUtc });
    }
}

internal sealed class SquadReviewDraftConfiguration : IEntityTypeConfiguration<SquadReviewDraft>
{
    public void Configure(EntityTypeBuilder<SquadReviewDraft> builder)
    {
        builder.Property(x => x.Feedback).HasMaxLength(SquadReview.FeedbackMaxLength);
        builder.HasOne<Squad>().WithMany().HasForeignKey(x => x.SquadId);
        builder.HasOne<Mentor>().WithMany().HasForeignKey(x => x.MentorId);
        builder.HasIndex(x => new { x.SquadId, x.MentorId }).IsUnique();
    }
}

internal sealed class SquadDelayConfiguration : IEntityTypeConfiguration<SquadDelay>
{
    public void Configure(EntityTypeBuilder<SquadDelay> builder)
    {
        builder.Property(x => x.Note).HasMaxLength(SquadDelay.NoteMaxLength);
        builder.HasOne<Squad>().WithMany().HasForeignKey(x => x.SquadId);
        builder.HasOne<Sprint>().WithMany().HasForeignKey(x => x.SprintId);
        builder.HasOne<Mentor>().WithMany().HasForeignKey(x => x.MentorId);
        builder.HasIndex(x => new { x.SquadId, x.CreatedUtc });
    }
}

internal sealed class SprintDateChangeRequestConfiguration : IEntityTypeConfiguration<SprintDateChangeRequest>
{
    public void Configure(EntityTypeBuilder<SprintDateChangeRequest> builder)
    {
        builder.Property(x => x.Reason).HasMaxLength(SprintDateChangeRequest.ReasonMaxLength);
        builder.Property(x => x.DecisionNote).HasMaxLength(SprintDateChangeRequest.ReasonMaxLength);
        builder.HasOne<Squad>().WithMany().HasForeignKey(x => x.SquadId);
        builder.HasOne<Sprint>().WithMany().HasForeignKey(x => x.SprintId);
        builder.HasOne<Mentor>().WithMany().HasForeignKey(x => x.MentorId);
        builder.HasIndex(x => new { x.Status, x.CreatedUtc });
        builder.HasIndex(x => x.SquadId);
    }
}

internal sealed class MentorReportConfiguration : IEntityTypeConfiguration<MentorReport>
{
    public void Configure(EntityTypeBuilder<MentorReport> builder)
    {
        builder.Property(x => x.Message).HasMaxLength(MentorReport.TextMaxLength);
        builder.Property(x => x.AdminReply).HasMaxLength(MentorReport.TextMaxLength);
        builder.HasOne<Mentor>().WithMany().HasForeignKey(x => x.MentorId);
        builder.HasOne<Squad>().WithMany().HasForeignKey(x => x.SquadId);
        builder.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId);
        builder.HasIndex(x => new { x.MentorId, x.CreatedUtc });
        builder.HasIndex(x => x.RepliedUtc);
    }
}

internal sealed class ProjectDeliverableConfiguration : IEntityTypeConfiguration<ProjectDeliverable>
{
    public void Configure(EntityTypeBuilder<ProjectDeliverable> builder)
    {
        builder.Property(x => x.Title).HasMaxLength(ProjectDeliverable.TitleMaxLength);
        builder.HasOne<Squad>().WithMany().HasForeignKey(x => x.SquadId);
        builder.HasIndex(x => new { x.SquadId, x.SortOrder });
    }
}
