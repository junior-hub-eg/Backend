using JuniorHub.Application.Abstractions;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Assistant;
using JuniorHub.Domain.Common;
using JuniorHub.Domain.Discovery;
using JuniorHub.Domain.Interns;
using JuniorHub.Domain.Learning;
using JuniorHub.Domain.Mentorship;
using JuniorHub.Domain.People;
using JuniorHub.Domain.Recruitment;
using JuniorHub.Domain.Tracks;
using JuniorHub.Infrastructure.Auth;
using JuniorHub.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence;

/// <summary>The SQL Server database of the demo (JH-DCS). One table per entity.</summary>
public sealed class JuniorHubDbContext(DbContextOptions<JuniorHubDbContext> options) : DbContext(options), IUnitOfWork
{
    /// <summary>
    /// All tables, including the migrations history, live in this schema. The database is shared with the
    /// first prototype API (dbo schema), whose tables have the same names but different columns.
    /// </summary>
    public const string Schema = "jh";

    // M1 School and people
    public DbSet<School> Schools => Set<School>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Teacher> Teachers => Set<Teacher>();
    public DbSet<Domain.Platform.PlatformSettings> PlatformSettings => Set<Domain.Platform.PlatformSettings>();

    // Teaching (23 Oct 2026)
    public DbSet<Domain.Teaching.SchoolClass> SchoolClasses => Set<Domain.Teaching.SchoolClass>();
    public DbSet<Domain.Teaching.ClassMembership> ClassMemberships => Set<Domain.Teaching.ClassMembership>();
    public DbSet<Domain.Teaching.Assignment> Assignments => Set<Domain.Teaching.Assignment>();
    public DbSet<Domain.Teaching.AssignmentSubmission> AssignmentSubmissions => Set<Domain.Teaching.AssignmentSubmission>();
    public DbSet<Domain.Teaching.LessonPlanItem> LessonPlanItems => Set<Domain.Teaching.LessonPlanItem>();
    public DbSet<Domain.Teaching.StudentQuestion> StudentQuestions => Set<Domain.Teaching.StudentQuestion>();
    public DbSet<Domain.Teaching.CurriculumUnit> CurriculumUnits => Set<Domain.Teaching.CurriculumUnit>();
    public DbSet<Domain.Teaching.CurriculumLesson> CurriculumLessons => Set<Domain.Teaching.CurriculumLesson>();
    public DbSet<Domain.Teaching.CurriculumProblem> CurriculumProblems => Set<Domain.Teaching.CurriculumProblem>();
    public DbSet<Domain.Teaching.StudentProblemAttempt> StudentProblemAttempts => Set<Domain.Teaching.StudentProblemAttempt>();
    public DbSet<Domain.Teaching.VideoSubjectLink> VideoSubjectLinks => Set<Domain.Teaching.VideoSubjectLink>();
    public DbSet<Domain.Teaching.VideoLinkCheck> VideoLinkChecks => Set<Domain.Teaching.VideoLinkCheck>();
    public DbSet<Domain.Teaching.ConceptVideo> ConceptVideos => Set<Domain.Teaching.ConceptVideo>();
    public DbSet<Domain.Teaching.ConceptLesson> ConceptLessons => Set<Domain.Teaching.ConceptLesson>();
    public DbSet<Domain.Teaching.ConceptLessonClass> ConceptLessonClasses => Set<Domain.Teaching.ConceptLessonClass>();
    public DbSet<Domain.Teaching.ConceptLessonCheck> ConceptLessonChecks => Set<Domain.Teaching.ConceptLessonCheck>();
    public DbSet<Domain.Teaching.GrammarPassage> GrammarPassages => Set<Domain.Teaching.GrammarPassage>();
    public DbSet<Domain.Teaching.GrammarProgress> GrammarProgress => Set<Domain.Teaching.GrammarProgress>();
    public DbSet<Domain.Teaching.GrammarExercise> GrammarExercises => Set<Domain.Teaching.GrammarExercise>();
    public DbSet<Domain.Teaching.GrammarTopicEntry> GrammarTopics => Set<Domain.Teaching.GrammarTopicEntry>();
    public DbSet<Domain.Teaching.GrammarCorrection> GrammarCorrections => Set<Domain.Teaching.GrammarCorrection>();

    // Teacher design (26 Oct 2026): class channels, the calendar, settings and nudges
    public DbSet<Domain.Teaching.ClassChannelMessage> ClassChannelMessages => Set<Domain.Teaching.ClassChannelMessage>();
    public DbSet<Domain.Teaching.TeacherEvent> TeacherEvents => Set<Domain.Teaching.TeacherEvent>();
    public DbSet<Domain.Teaching.TeacherSettings> TeacherSettings => Set<Domain.Teaching.TeacherSettings>();
    public DbSet<Domain.Teaching.StudentNudge> StudentNudges => Set<Domain.Teaching.StudentNudge>();
    public DbSet<Parent> Parents => Set<Parent>();
    public DbSet<ActivationInvite> ActivationInvites => Set<ActivationInvite>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<Domain.Platform.Notification> Notifications => Set<Domain.Platform.Notification>();

    // M2 Tracks and discovery
    public DbSet<Track> Tracks => Set<Track>();
    public DbSet<TrackVideo> TrackVideos => Set<TrackVideo>();
    public DbSet<TrackVideoView> TrackVideoViews => Set<TrackVideoView>();
    public DbSet<TrackQuizQuestion> TrackQuizQuestions => Set<TrackQuizQuestion>();
    public DbSet<TrackQuizAttempt> TrackQuizAttempts => Set<TrackQuizAttempt>();
    public DbSet<TrackCertificate> TrackCertificates => Set<TrackCertificate>();
    public DbSet<DiscoveryInterview> DiscoveryInterviews => Set<DiscoveryInterview>();
    public DbSet<DiscoveryAnswer> DiscoveryAnswers => Set<DiscoveryAnswer>();
    public DbSet<DiscoveryRecommendation> DiscoveryRecommendations => Set<DiscoveryRecommendation>();
    public DbSet<StudentTrack> StudentTracks => Set<StudentTrack>();

    // M3 Learning and Try on Subject
    public DbSet<Module> Modules => Set<Module>();
    public DbSet<LevelExamAttempt> LevelExamAttempts => Set<LevelExamAttempt>();
    public DbSet<Lesson> Lessons => Set<Lesson>();
    public DbSet<LessonQuestion> LessonQuestions => Set<LessonQuestion>();
    public DbSet<LessonProgress> LessonProgress => Set<LessonProgress>();
    public DbSet<SchoolLesson> SchoolLessons => Set<SchoolLesson>();
    public DbSet<LessonLink> LessonLinks => Set<LessonLink>();
    public DbSet<Badge> Badges => Set<Badge>();
    public DbSet<StudentBadge> StudentBadges => Set<StudentBadge>();
    public DbSet<XpTransaction> XpTransactions => Set<XpTransaction>();
    public DbSet<XpRule> XpRules => Set<XpRule>();

    // M4 Mentorship
    public DbSet<Mentor> Mentors => Set<Mentor>();
    public DbSet<MentorAssignment> MentorAssignments => Set<MentorAssignment>();
    public DbSet<MentorChangeRequest> MentorChangeRequests => Set<MentorChangeRequest>();
    public DbSet<TrackChangeRequest> TrackChangeRequests => Set<TrackChangeRequest>();
    public DbSet<MentorTrack> MentorTracks => Set<MentorTrack>();
    public DbSet<MentorTrackRequest> MentorTrackRequests => Set<MentorTrackRequest>();
    public DbSet<JuniorHub.Domain.Platform.Announcement> Announcements => Set<JuniorHub.Domain.Platform.Announcement>();
    public DbSet<MentorSlot> MentorSlots => Set<MentorSlot>();
    public DbSet<SessionFeedback> SessionFeedbacks => Set<SessionFeedback>();
    public DbSet<DirectMessage> DirectMessages => Set<DirectMessage>();

    // M5 Interns
    public DbSet<Squad> Squads => Set<Squad>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectLink> ProjectLinks => Set<ProjectLink>();
    public DbSet<SquadMember> SquadMembers => Set<SquadMember>();
    public DbSet<ProjectUseCase> ProjectUseCases => Set<ProjectUseCase>();
    public DbSet<SquadWorkLink> SquadWorkLinks => Set<SquadWorkLink>();
    public DbSet<ProjectActivity> ProjectActivities => Set<ProjectActivity>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<PeerReview> PeerReviews => Set<PeerReview>();
    public DbSet<MentorSession> MentorSessions => Set<MentorSession>();
    public DbSet<SquadReview> SquadReviews => Set<SquadReview>();
    public DbSet<Sprint> Sprints => Set<Sprint>();
    public DbSet<SquadTask> SquadTasks => Set<SquadTask>();
    public DbSet<SquadChatMessage> SquadChatMessages => Set<SquadChatMessage>();
    public DbSet<SquadChatRead> SquadChatReads => Set<SquadChatRead>();

    // The mentor area (design of 26 Oct 2026)
    public DbSet<StudentReview> StudentReviews => Set<StudentReview>();
    public DbSet<SquadReviewDraft> SquadReviewDrafts => Set<SquadReviewDraft>();
    public DbSet<SquadDelay> SquadDelays => Set<SquadDelay>();
    public DbSet<SprintDateChangeRequest> SprintDateChangeRequests => Set<SprintDateChangeRequest>();
    public DbSet<MentorReport> MentorReports => Set<MentorReport>();
    public DbSet<ProjectDeliverable> ProjectDeliverables => Set<ProjectDeliverable>();
    public DbSet<MentorTimeOff> MentorTimeOffs => Set<MentorTimeOff>();
    public DbSet<MentorStudentNote> MentorStudentNotes => Set<MentorStudentNote>();
    public DbSet<MentorAnnouncement> MentorAnnouncements => Set<MentorAnnouncement>();
    public DbSet<MentorAnnouncementRecipient> MentorAnnouncementRecipients => Set<MentorAnnouncementRecipient>();
    public DbSet<MentorNotificationSettings> MentorNotificationSettings => Set<MentorNotificationSettings>();
    public DbSet<ReportExport> ReportExports => Set<ReportExport>();

    // M6 Recruitment (Simulation)
    public DbSet<JobPosting> JobPostings => Set<JobPosting>();
    public DbSet<RecruitmentQuestion> RecruitmentQuestions => Set<RecruitmentQuestion>();
    public DbSet<JobApplication> JobApplications => Set<JobApplication>();
    public DbSet<SimulationAttempt> SimulationAttempts => Set<SimulationAttempt>();
    public DbSet<SimulationCertificate> SimulationCertificates => Set<SimulationCertificate>();

    // M7 Activity
    public DbSet<ActivityEvent> ActivityEvents => Set<ActivityEvent>();

    // Student assistant (docs/assistant-ai-contract.md), not in JH-DCS v0.1
    public DbSet<AssistantConversation> AssistantConversations => Set<AssistantConversation>();
    public DbSet<AssistantMessage> AssistantMessages => Set<AssistantMessage>();

    // The one chat of every dashboard (27 Oct 2026)
    public DbSet<Domain.Chat.Conversation> Conversations => Set<Domain.Chat.Conversation>();
    public DbSet<Domain.Chat.ConversationMember> ConversationMembers => Set<Domain.Chat.ConversationMember>();
    public DbSet<Domain.Chat.ChatMessage> ChatMessages => Set<Domain.Chat.ChatMessage>();
    public DbSet<Domain.Chat.ChatAttachment> ChatAttachments => Set<Domain.Chat.ChatAttachment>();
    public DbSet<Domain.Chat.ChatReport> ChatReports => Set<Domain.Chat.ChatReport>();

    // Security and audit log of the admin pages (26 Oct 2026)
    public DbSet<Domain.Platform.AdminAuditEntry> AdminAuditEntries => Set<Domain.Platform.AdminAuditEntry>();
    public DbSet<Domain.Platform.LoginAttempt> LoginAttempts => Set<Domain.Platform.LoginAttempt>();

    // Scheduled report emails (26 Oct 2026)
    public DbSet<Domain.Platform.ReportSchedule> ReportSchedules => Set<Domain.Platform.ReportSchedule>();

    // Technical tables, not in JH-DCS
    internal DbSet<StoredRefreshToken> RefreshTokens => Set<StoredRefreshToken>();
    internal DbSet<StoredOneTimeCode> OneTimeCodes => Set<StoredOneTimeCode>();

    public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (Exception exception) when (LostRace(exception))
        {
            ChangeTracker.Clear();
            return false;
        }
    }

    /// <summary>
    /// 2601/2627: a unique index or key already has this value (the other request's row is kept). 1205: SQL Server chose this
    /// save as a deadlock victim and rolled it back. EF wraps the deadlock in an InvalidOperationException.
    /// </summary>
    private static bool LostRace(Exception exception)
    {
        for (var e = exception; e is not null; e = e.InnerException)
            if (e is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 or 1205 }) return true;
        return false;
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // JH-DCS §2: enums are stored as readable text, nvarchar(30).
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(30);

        // JH-DCS §2: all timestamps are UTC. Mark them UTC again when read back.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<NullableUtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(JuniorHubDbContext).Assembly);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            // Ids are generated by the application (JH-DCS §2).
            if (typeof(Entity).IsAssignableFrom(entityType.ClrType))
                entityType.FindProperty(nameof(Entity.Id))!.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;

            // The application never deletes (JH-DCS §2); the demo reset clears tables itself.
            // Restrict also avoids SQL Server's "multiple cascade paths" error.
            foreach (var foreignKey in entityType.GetForeignKeys())
                foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }
}
