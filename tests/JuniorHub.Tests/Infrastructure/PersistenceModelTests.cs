using JuniorHub.Domain.Common;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace JuniorHub.Tests.Infrastructure;

/// <summary>Checks the EF Core model against JH-DCS without needing a database.</summary>
public sealed class PersistenceModelTests : IDisposable
{
    private readonly JuniorHubDbContext _db = new(
        new DbContextOptionsBuilder<JuniorHubDbContext>().UseSqlServer("Server=unused;Database=unused").Options);

    private IModel Model => _db.Model;

    public void Dispose() => _db.Dispose();

    [Fact]
    public void Every_domain_entity_is_mapped()
    {
        var domainEntities = typeof(global::JuniorHub.Domain.AssemblyReference).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && t.IsSubclassOf(typeof(Entity)))
            .ToHashSet();

        // Besides the JH-DCS entities, only technical Infrastructure tables are mapped.
        var mapped = Model.GetEntityTypes().Select(e => e.ClrType).ToHashSet();
        var technical = mapped.Where(t => t.Assembly == typeof(JuniorHubDbContext).Assembly).Select(t => t.Name);

        // The 34 JH-DCS entities, plus ActivationInvite for the school activation pages and SquadWorkLink for the
        // session page (decision of 20 Oct 2026).
        Assert.Equal(109, domainEntities.Count); // + PeerReview, phase E (3 Dec 2026); + LeaveRequest, the internship watch (3 Dec 2026); + ProjectActivity, the GitHub and Figma webhooks (2 Dec 2026); + ConceptVideo, ConceptLesson, ConceptLessonClass, ConceptLessonCheck, the AI concept videos (30 Oct 2026); + Conversation, ConversationMember, ChatMessage, ChatAttachment, ChatReport, the one chat (27 Oct 2026); + Project, ProjectLink, the project catalog (27 Oct 2026); + ReportSchedule (26 Oct 2026); + TrackChangeRequest (26 Oct 2026); + TrackCertificate, XpRule (admin rewards), AdminAuditEntry, LoginAttempt (26 Oct 2026); + GrammarTopicEntry, GrammarCorrection, ClassChannelMessage, TeacherEvent, TeacherSettings, StudentNudge (26 Oct 2026); + 12 for the mentor area (26 Oct 2026); + LevelExamAttempt (21 Oct 2026) // + MentorSession, SquadReview (21 Oct 2026) // + Teacher, PlatformSettings, 6 teaching entities (23 Oct 2026) // + MentorChangeRequest, ProjectUseCase, Announcement, MentorTrack, MentorTrackRequest, VideoSubjectLink, VideoLinkCheck, GrammarPassage, GrammarProgress, GrammarExercise (25 Oct 2026)
        // + AssistantConversation, AssistantMessage (student assistant) // + SquadChatMessage, SquadChatRead (22 Oct 2026)
        // + 10 new entities for gaps (24 Oct 2026)
        Assert.Subset(mapped, domainEntities);
        Assert.Equal(["StoredOneTimeCode", "StoredRefreshToken"], technical.Order());
    }

    [Fact]
    public void Every_table_is_in_the_jh_schema_away_from_the_prototype_tables()
    {
        // The database is shared with the first prototype API, whose dbo tables have the same names.
        var outside = Model.GetEntityTypes().Where(e => e.GetSchema() != "jh").Select(e => e.GetTableName());
        Assert.Empty(outside);
    }

    [Fact]
    public void The_migrations_match_the_model()
    {
        // Fails when an entity or configuration changes without a new migration.
        Assert.False(_db.Database.HasPendingModelChanges(), "Run: dotnet ef migrations add <Name> --project src/JuniorHub.Infrastructure --startup-project src/JuniorHub.Api --output-dir Persistence/Migrations");
    }

    public static TheoryData<string, string[], string?> UniqueIndexes => new()
    {
        { "Users", ["Email"], null },                                       // DR-01
        { "StudentTracks", ["StudentId", "TrackId"], "[Status] = N'Active'" }, // several tracks, each active once (replaces DR-02)
        { "MentorAssignments", ["StudentId", "TrackId"], "[EndedUtc] IS NULL" }, // a mentor per track (21 Oct 2026)
        { "XpTransactions", ["StudentId", "Reason", "SourceId"], null },    // DR-04
        { "JobApplications", ["StudentId", "JobPostingId"], null },         // DR-05
        { "DiscoveryRecommendations", ["InterviewId", "Rank"], null },      // DR-06
        { "DiscoveryAnswers", ["InterviewId", "OrderIndex"], null },        // DR-07
        { "Sprints", ["SquadId"], "[Status] = N'Active'" },                 // DR-09
        { "SquadMembers", ["StudentId"], "[LeftUtc] IS NULL" },             // DR-10: one current squad (21 Oct 2026)
        { "Students", ["StudentRef"], null },
        { "Tracks", ["Code"], null },
        { "Badges", ["Code"], null },
        { "TrackVideoViews", ["StudentId", "TrackVideoId"], null },
        { "LessonProgress", ["StudentId", "LessonId"], null },
        { "StudentBadges", ["StudentId", "BadgeId"], null },
        { "SimulationCertificates", ["CertificateCode"], null },
        { "ActivationInvites", ["Code"], null },
        { "ActivationInvites", ["LinkToken"], null },
        { "RefreshTokens", ["TokenHash"], null },
        { "AssistantMessages", ["ConversationId", "OrderIndex"], null },
        { "SquadChatReads", ["SquadId", "ReaderId", "PartnerId"], null },  // one read mark per chat (22 Oct 2026)
        { "Roles", ["Name"], null },
        { "RolePermissions", ["RoleId", "Area"], null },
        { "SessionFeedbacks", ["SessionId"], null },
        { "ReportSchedules", ["UserId"], null },                            // one report schedule per user (26 Oct 2026)
    };

    [Theory]
    [MemberData(nameof(UniqueIndexes))]
    public void Data_rules_are_enforced_by_unique_indexes(string table, string[] columns, string? filter)
    {
        var entity = Model.GetEntityTypes().Single(e => e.GetTableName() == table);
        var index = entity.GetIndexes().SingleOrDefault(i => i.Properties.Select(p => p.GetColumnName()).SequenceEqual(columns));

        Assert.NotNull(index);
        Assert.True(index.IsUnique, $"{table}({string.Join(", ", columns)}) must be unique.");
        Assert.Equal(filter, index.GetFilter());
    }

    [Fact]
    public void Nothing_is_deleted_by_cascade()
    {
        var cascading = Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys())
            .Where(fk => fk.DeleteBehavior != DeleteBehavior.Restrict)
            .Select(fk => $"{fk.DeclaringEntityType.ClrType.Name} -> {fk.PrincipalEntityType.ClrType.Name}");

        Assert.Empty(cascading);
    }

    [Fact]
    public void Enums_are_stored_as_text_of_at_most_30_characters()
    {
        var enumProperties = Model.GetEntityTypes().SelectMany(e => e.GetProperties())
            .Where(p => (Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType).IsEnum)
            .ToList();

        Assert.NotEmpty(enumProperties);
        Assert.All(enumProperties, p =>
        {
            Assert.Equal(typeof(string), p.GetProviderClrType());
            Assert.Equal(30, p.GetMaxLength());
        });
    }

    [Fact]
    public void No_column_can_hold_audio()
    {
        // BR-05, DR-08
        var audioColumns = Model.GetEntityTypes().SelectMany(e => e.GetProperties())
            .Where(p => p.Name.Contains("Audio", StringComparison.OrdinalIgnoreCase) || p.ClrType == typeof(byte[]))
            .Select(p => $"{p.DeclaringType.ClrType.Name}.{p.Name}");

        Assert.Empty(audioColumns);
    }

    [Fact]
    public void Ids_are_generated_by_the_application()
    {
        var generated = Model.GetEntityTypes()
            .Select(e => e.FindPrimaryKey()!.Properties.Single())
            .Where(p => p.ValueGenerated != ValueGenerated.Never)
            .Select(p => p.DeclaringType.ClrType.Name);

        Assert.Empty(generated);
    }
}
