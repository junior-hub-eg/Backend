using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Api;

public static class DomainSeeder
{
    private static readonly Guid[] TrackIds =
    [
        Guid.Parse("10000000-0000-0000-0000-000000000001"), Guid.Parse("10000000-0000-0000-0000-000000000002"),
        Guid.Parse("10000000-0000-0000-0000-000000000003"), Guid.Parse("10000000-0000-0000-0000-000000000004"),
        Guid.Parse("10000000-0000-0000-0000-000000000005"), Guid.Parse("10000000-0000-0000-0000-000000000006"),
        Guid.Parse("10000000-0000-0000-0000-000000000007"), Guid.Parse("10000000-0000-0000-0000-000000000008")
    ];
    private static readonly Guid SquadId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid MentorId = Guid.Parse("30000000-0000-0000-0000-000000000001");
    private static readonly Guid StudentId = Guid.Parse("f6cf1bb9-5665-4429-b85a-14dd52ecc903");

    // The current hosted database may already contain the Identity schema. EnsureCreated does not add tables
    // to an existing database, so create only these additive feature tables, without dropping or altering data.
    public static Task EnsureSchemaAsync(AuthDbContext db) => db.Database.ExecuteSqlRawAsync("""
IF OBJECT_ID(N'dbo.LearningTracks', N'U') IS NULL CREATE TABLE dbo.LearningTracks (Id uniqueidentifier NOT NULL PRIMARY KEY, Name nvarchar(80) NOT NULL, Category nvarchar(80) NOT NULL, Description nvarchar(1000) NOT NULL);
IF OBJECT_ID(N'dbo.LearningLessons', N'U') IS NULL CREATE TABLE dbo.LearningLessons (Id uniqueidentifier NOT NULL PRIMARY KEY, TrackId uniqueidentifier NOT NULL, [Order] int NOT NULL, Title nvarchar(160) NOT NULL, VideoUrl nvarchar(1000) NULL, DurationMinutes int NOT NULL);
IF OBJECT_ID(N'dbo.Mentors', N'U') IS NULL CREATE TABLE dbo.Mentors (Id uniqueidentifier NOT NULL PRIMARY KEY, FullName nvarchar(120) NOT NULL, Specialty nvarchar(120) NOT NULL, Bio nvarchar(1000) NOT NULL);
IF OBJECT_ID(N'dbo.StudentMentors', N'U') IS NULL CREATE TABLE dbo.StudentMentors (Id uniqueidentifier NOT NULL PRIMARY KEY, StudentId uniqueidentifier NOT NULL, MentorId uniqueidentifier NOT NULL, StartedUtc datetimeoffset NOT NULL, EndedUtc datetimeoffset NULL);
IF OBJECT_ID(N'dbo.Squads', N'U') IS NULL CREATE TABLE dbo.Squads (Id uniqueidentifier NOT NULL PRIMARY KEY, Name nvarchar(120) NOT NULL, Track nvarchar(80) NOT NULL, SprintName nvarchar(120) NOT NULL, SprintEndsUtc datetimeoffset NOT NULL);
IF OBJECT_ID(N'dbo.SquadMembers', N'U') IS NULL CREATE TABLE dbo.SquadMembers (Id uniqueidentifier NOT NULL PRIMARY KEY, SquadId uniqueidentifier NOT NULL, StudentId uniqueidentifier NOT NULL);
IF OBJECT_ID(N'dbo.SprintTasks', N'U') IS NULL CREATE TABLE dbo.SprintTasks (Id uniqueidentifier NOT NULL PRIMARY KEY, SquadId uniqueidentifier NOT NULL, Title nvarchar(160) NOT NULL, Description nvarchar(1000) NOT NULL, Status nvarchar(20) NOT NULL, Points int NOT NULL, AssignedStudentId uniqueidentifier NULL);
IF OBJECT_ID(N'dbo.DemoJobs', N'U') IS NULL CREATE TABLE dbo.DemoJobs (Id uniqueidentifier NOT NULL PRIMARY KEY, Title nvarchar(160) NOT NULL, Company nvarchar(160) NOT NULL, Track nvarchar(80) NOT NULL, Description nvarchar(1000) NOT NULL);
IF OBJECT_ID(N'dbo.JobApplications', N'U') IS NULL CREATE TABLE dbo.JobApplications (Id uniqueidentifier NOT NULL PRIMARY KEY, StudentId uniqueidentifier NOT NULL, JobId uniqueidentifier NOT NULL, Status nvarchar(30) NOT NULL, Score int NULL, AppliedUtc datetimeoffset NOT NULL);
IF OBJECT_ID(N'dbo.StudentActivities', N'U') IS NULL CREATE TABLE dbo.StudentActivities (Id uniqueidentifier NOT NULL PRIMARY KEY, StudentId uniqueidentifier NOT NULL, Kind nvarchar(60) NOT NULL, ItemId uniqueidentifier NOT NULL, CompletedUtc datetimeoffset NOT NULL);
IF OBJECT_ID(N'dbo.XpTransactions', N'U') IS NULL CREATE TABLE dbo.XpTransactions (Id uniqueidentifier NOT NULL PRIMARY KEY, StudentId uniqueidentifier NOT NULL, Reason nvarchar(60) NOT NULL, SourceId uniqueidentifier NOT NULL, Points int NOT NULL, CreatedUtc datetimeoffset NOT NULL);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_LearningTracks_Name' AND object_id=OBJECT_ID(N'dbo.LearningTracks')) CREATE UNIQUE INDEX IX_LearningTracks_Name ON dbo.LearningTracks(Name);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_LearningLessons_TrackId_Order' AND object_id=OBJECT_ID(N'dbo.LearningLessons')) CREATE UNIQUE INDEX IX_LearningLessons_TrackId_Order ON dbo.LearningLessons(TrackId,[Order]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_SquadMembers_StudentId' AND object_id=OBJECT_ID(N'dbo.SquadMembers')) CREATE UNIQUE INDEX IX_SquadMembers_StudentId ON dbo.SquadMembers(StudentId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_JobApplications_StudentId_JobId' AND object_id=OBJECT_ID(N'dbo.JobApplications')) CREATE UNIQUE INDEX IX_JobApplications_StudentId_JobId ON dbo.JobApplications(StudentId,JobId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_StudentActivities_StudentId_Kind_ItemId' AND object_id=OBJECT_ID(N'dbo.StudentActivities')) CREATE UNIQUE INDEX IX_StudentActivities_StudentId_Kind_ItemId ON dbo.StudentActivities(StudentId,Kind,ItemId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_XpTransactions_StudentId_Reason_SourceId' AND object_id=OBJECT_ID(N'dbo.XpTransactions')) CREATE UNIQUE INDEX IX_XpTransactions_StudentId_Reason_SourceId ON dbo.XpTransactions(StudentId,Reason,SourceId);
""");

    public static async Task SeedAsync(AuthDbContext db)
    {
        string[] names = ["Mobile Development", "Frontend", "Backend", "UI/UX Design", "Artificial Intelligence", "Testing", "Data Science", "Game Development"];
        string[] descriptions = ["ابدأ ببناء تطبيقات الهاتف.", "أنشئ واجهات ويب تفاعلية.", "تعلّم بناء واجهات API وقواعد البيانات.", "صمّم تجارب استخدام واضحة.", "اكتشف أساسيات الذكاء الاصطناعي.", "تعلّم اختبار البرمجيات واكتشاف الأخطاء.", "حلّل البيانات واعرض النتائج.", "اصنع ألعابًا رقمية بسيطة."];
        for (var i = 0; i < names.Length; i++)
        {
            if (!await db.LearningTracks.AnyAsync(x => x.Id == TrackIds[i]))
                db.LearningTracks.Add(new LearningTrack { Id = TrackIds[i], Name = names[i], Category = names[i], Description = descriptions[i] });
            if (!await db.LearningLessons.AnyAsync(x => x.TrackId == TrackIds[i]))
                for (var lesson = 1; lesson <= 4; lesson++) db.LearningLessons.Add(new LearningLesson
                {
                    Id = Guid.Parse($"{i + 1:00000000}-0000-0000-0000-{lesson:000000000000}"), TrackId = TrackIds[i], Order = lesson,
                    Title = lesson == 1 ? $"مقدمة في {names[i]}" : $"الدرس {lesson}: {names[i]}", DurationMinutes = 12
                });
        }
        if (!await db.Mentors.AnyAsync()) db.Mentors.Add(new MentorProfile { Id = MentorId, FullName = "Ahmed Yasser", Specialty = "Web Development", Bio = "مرشد تقني يساعد الطلاب على بناء مشاريعهم." });
        if (!await db.StudentMentors.AnyAsync(x => x.StudentId == StudentId && x.EndedUtc == null)) db.StudentMentors.Add(new StudentMentor { Id = Guid.NewGuid(), StudentId = StudentId, MentorId = MentorId, StartedUtc = DateTimeOffset.UtcNow });
        if (!await db.Squads.AnyAsync()) db.Squads.Add(new Squad { Id = SquadId, Name = "Squad 24", Track = "Frontend Development", SprintName = "Sprint 04", SprintEndsUtc = DateTimeOffset.UtcNow.AddDays(7) });
        if (!await db.SquadMembers.AnyAsync(x => x.StudentId == StudentId)) db.SquadMembers.Add(new SquadMember { Id = Guid.NewGuid(), SquadId = SquadId, StudentId = StudentId });
        if (!await db.SprintTasks.AnyAsync())
            foreach (var (title, status) in new[] { ("Build Login page", "InProgress"), ("Create responsive navigation", "ToDo"), ("Review landing page", "Review") })
                db.SprintTasks.Add(new SprintTask { Id = Guid.NewGuid(), SquadId = SquadId, Title = title, Description = "مهمة تجريبية ضمن السبرنت الحالي.", Status = status, Points = 5, AssignedStudentId = StudentId });
        if (!await db.DemoJobs.AnyAsync())
        {
            db.DemoJobs.Add(new DemoJob { Id = Guid.Parse("40000000-0000-0000-0000-000000000001"), Title = "Junior Frontend Developer", Company = "Demo Studio", Track = "Frontend", Description = "تدريب تجريبي على تطوير الواجهات." });
            db.DemoJobs.Add(new DemoJob { Id = Guid.Parse("40000000-0000-0000-0000-000000000002"), Title = "Junior QA Tester", Company = "Sample Labs", Track = "Testing", Description = "محاكاة فرصة تدريب في اختبار البرمجيات." });
        }
        await db.SaveChangesAsync();
    }
}
