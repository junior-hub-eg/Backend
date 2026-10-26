IF OBJECT_ID(N'[jh].[__EFMigrationsHistory]') IS NULL
BEGIN
    IF SCHEMA_ID(N'jh') IS NULL EXEC(N'CREATE SCHEMA [jh];');
    CREATE TABLE [jh].[__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    IF SCHEMA_ID(N'jh') IS NULL EXEC(N'CREATE SCHEMA [jh];');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[Badges] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(40) NOT NULL,
        [Name] nvarchar(80) NOT NULL,
        [Type] nvarchar(30) NOT NULL,
        [IconKey] nvarchar(40) NOT NULL,
        CONSTRAINT [PK_Badges] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[SchoolLessons] (
        [Id] uniqueidentifier NOT NULL,
        [Subject] nvarchar(30) NOT NULL,
        [Grade] int NOT NULL,
        [Unit] nvarchar(80) NOT NULL,
        [Title] nvarchar(120) NOT NULL,
        CONSTRAINT [PK_SchoolLessons] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[Schools] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [City] nvarchar(80) NULL,
        [Country] nvarchar(30) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Schools] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[Tracks] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(20) NOT NULL,
        [Name] nvarchar(60) NOT NULL,
        [ShortDescription] nvarchar(200) NOT NULL,
        [DiscoveryProfile] nvarchar(2000) NOT NULL,
        [IconKey] nvarchar(40) NOT NULL,
        [SortOrder] int NOT NULL,
        [HasLessons] bit NOT NULL,
        CONSTRAINT [PK_Tracks] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[Users] (
        [Id] uniqueidentifier NOT NULL,
        [Email] nvarchar(256) NOT NULL,
        [PasswordHash] nvarchar(max) NOT NULL,
        [Role] nvarchar(30) NOT NULL,
        [FullName] nvarchar(150) NOT NULL,
        [IsActive] bit NOT NULL,
        [FailedLoginCount] int NOT NULL,
        [LockoutEndUtc] datetime2 NULL,
        [LastLoginUtc] datetime2 NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[Squads] (
        [Id] uniqueidentifier NOT NULL,
        [SchoolId] uniqueidentifier NOT NULL,
        [Name] nvarchar(60) NOT NULL,
        [ProjectTitle] nvarchar(120) NOT NULL,
        [ProjectDescription] nvarchar(1000) NOT NULL,
        CONSTRAINT [PK_Squads] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Squads_Schools_SchoolId] FOREIGN KEY ([SchoolId]) REFERENCES [jh].[Schools] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[JobPostings] (
        [Id] uniqueidentifier NOT NULL,
        [CompanyName] nvarchar(100) NOT NULL,
        [Role] nvarchar(100) NOT NULL,
        [TrackId] uniqueidentifier NOT NULL,
        [Level] nvarchar(30) NOT NULL,
        [Skills] nvarchar(300) NOT NULL,
        [Description] nvarchar(1500) NOT NULL,
        [IsSimulation] bit NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_JobPostings] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_JobPostings_Tracks_TrackId] FOREIGN KEY ([TrackId]) REFERENCES [jh].[Tracks] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[Mentors] (
        [Id] uniqueidentifier NOT NULL,
        [FullName] nvarchar(150) NOT NULL,
        [Title] nvarchar(120) NOT NULL,
        [TrackId] uniqueidentifier NOT NULL,
        [PhotoUrl] nvarchar(500) NOT NULL,
        [YearsOfExperience] int NOT NULL,
        [Rating] decimal(2,1) NOT NULL,
        [Languages] nvarchar(100) NOT NULL,
        [Availability] nvarchar(100) NOT NULL,
        [Bio] nvarchar(1000) NOT NULL,
        [Skills] nvarchar(300) NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Mentors] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Mentors_Tracks_TrackId] FOREIGN KEY ([TrackId]) REFERENCES [jh].[Tracks] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[Modules] (
        [Id] uniqueidentifier NOT NULL,
        [TrackId] uniqueidentifier NOT NULL,
        [Title] nvarchar(120) NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_Modules] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Modules_Tracks_TrackId] FOREIGN KEY ([TrackId]) REFERENCES [jh].[Tracks] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[TrackQuizQuestions] (
        [Id] uniqueidentifier NOT NULL,
        [TrackId] uniqueidentifier NOT NULL,
        [Prompt] nvarchar(500) NOT NULL,
        [Options] nvarchar(max) NOT NULL,
        [CorrectOptionIndex] int NOT NULL,
        [Explanation] nvarchar(300) NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_TrackQuizQuestions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TrackQuizQuestions_Tracks_TrackId] FOREIGN KEY ([TrackId]) REFERENCES [jh].[Tracks] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[TrackVideos] (
        [Id] uniqueidentifier NOT NULL,
        [TrackId] uniqueidentifier NOT NULL,
        [Title] nvarchar(120) NOT NULL,
        [FileUrl] nvarchar(500) NOT NULL,
        [PosterUrl] nvarchar(500) NULL,
        [DurationSeconds] int NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_TrackVideos] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TrackVideos_Tracks_TrackId] FOREIGN KEY ([TrackId]) REFERENCES [jh].[Tracks] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[Students] (
        [Id] uniqueidentifier NOT NULL,
        [SchoolId] uniqueidentifier NOT NULL,
        [Grade] int NOT NULL,
        [ClassName] nvarchar(10) NOT NULL,
        [PhotoUrl] nvarchar(500) NULL,
        [StudentRef] uniqueidentifier NOT NULL,
        [ActiveTrackId] uniqueidentifier NULL,
        [TotalXp] int NOT NULL,
        [StreakDays] int NOT NULL,
        [LastActiveDate] date NULL,
        CONSTRAINT [PK_Students] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Students_Schools_SchoolId] FOREIGN KEY ([SchoolId]) REFERENCES [jh].[Schools] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Students_Tracks_ActiveTrackId] FOREIGN KEY ([ActiveTrackId]) REFERENCES [jh].[Tracks] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Students_Users_Id] FOREIGN KEY ([Id]) REFERENCES [jh].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[Sprints] (
        [Id] uniqueidentifier NOT NULL,
        [SquadId] uniqueidentifier NOT NULL,
        [Name] nvarchar(60) NOT NULL,
        [StartDate] date NOT NULL,
        [EndDate] date NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        CONSTRAINT [PK_Sprints] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Sprints_Squads_SquadId] FOREIGN KEY ([SquadId]) REFERENCES [jh].[Squads] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[RecruitmentQuestions] (
        [Id] uniqueidentifier NOT NULL,
        [JobPostingId] uniqueidentifier NOT NULL,
        [Prompt] nvarchar(600) NOT NULL,
        [Options] nvarchar(max) NOT NULL,
        [CorrectOptionIndex] int NOT NULL,
        [Feedback] nvarchar(300) NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_RecruitmentQuestions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RecruitmentQuestions_JobPostings_JobPostingId] FOREIGN KEY ([JobPostingId]) REFERENCES [jh].[JobPostings] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[Lessons] (
        [Id] uniqueidentifier NOT NULL,
        [ModuleId] uniqueidentifier NOT NULL,
        [Title] nvarchar(120) NOT NULL,
        [Concept] nvarchar(60) NOT NULL,
        [VideoUrl] nvarchar(500) NOT NULL,
        [DurationSeconds] int NOT NULL,
        [TryItStarterCode] nvarchar(4000) NOT NULL,
        [TryItExpectedOutput] nvarchar(500) NOT NULL,
        [XpReward] int NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_Lessons] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Lessons_Modules_ModuleId] FOREIGN KEY ([ModuleId]) REFERENCES [jh].[Modules] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[ActivityEvents] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [SchoolId] uniqueidentifier NOT NULL,
        [Type] nvarchar(30) NOT NULL,
        [Text] nvarchar(200) NOT NULL,
        [RelatedId] uniqueidentifier NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_ActivityEvents] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ActivityEvents_Schools_SchoolId] FOREIGN KEY ([SchoolId]) REFERENCES [jh].[Schools] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ActivityEvents_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[DiscoveryInterviews] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [Mode] nvarchar(30) NOT NULL,
        [MaxQuestions] int NOT NULL,
        [ResultSource] nvarchar(30) NULL,
        [AiSummary] nvarchar(1500) NULL,
        [PromptVersion] nvarchar(60) NULL,
        [ModelId] nvarchar(80) NULL,
        [StartedUtc] datetime2 NOT NULL,
        [CompletedUtc] datetime2 NULL,
        CONSTRAINT [PK_DiscoveryInterviews] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_DiscoveryInterviews_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[JobApplications] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [JobPostingId] uniqueidentifier NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [AppliedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_JobApplications] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_JobApplications_JobPostings_JobPostingId] FOREIGN KEY ([JobPostingId]) REFERENCES [jh].[JobPostings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_JobApplications_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[MentorAssignments] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [MentorId] uniqueidentifier NOT NULL,
        [StartedUtc] datetime2 NOT NULL,
        [EndedUtc] datetime2 NULL,
        CONSTRAINT [PK_MentorAssignments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MentorAssignments_Mentors_MentorId] FOREIGN KEY ([MentorId]) REFERENCES [jh].[Mentors] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MentorAssignments_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[Parents] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [FullName] nvarchar(150) NOT NULL,
        [Relation] nvarchar(30) NOT NULL,
        CONSTRAINT [PK_Parents] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Parents_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[SquadMembers] (
        [Id] uniqueidentifier NOT NULL,
        [SquadId] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [Role] nvarchar(30) NOT NULL,
        [JoinedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_SquadMembers] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SquadMembers_Squads_SquadId] FOREIGN KEY ([SquadId]) REFERENCES [jh].[Squads] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SquadMembers_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[StudentBadges] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [BadgeId] uniqueidentifier NOT NULL,
        [EarnedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_StudentBadges] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_StudentBadges_Badges_BadgeId] FOREIGN KEY ([BadgeId]) REFERENCES [jh].[Badges] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentBadges_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[StudentTracks] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [TrackId] uniqueidentifier NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [Source] nvarchar(30) NOT NULL,
        [SelectedUtc] datetime2 NOT NULL,
        [EndedUtc] datetime2 NULL,
        CONSTRAINT [PK_StudentTracks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_StudentTracks_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentTracks_Tracks_TrackId] FOREIGN KEY ([TrackId]) REFERENCES [jh].[Tracks] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[TrackQuizAttempts] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [TrackId] uniqueidentifier NOT NULL,
        [Score] int NOT NULL,
        [Total] int NOT NULL,
        [Passed] bit NOT NULL,
        [AnswersJson] nvarchar(max) NOT NULL,
        [SubmittedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_TrackQuizAttempts] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TrackQuizAttempts_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TrackQuizAttempts_Tracks_TrackId] FOREIGN KEY ([TrackId]) REFERENCES [jh].[Tracks] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[TrackVideoViews] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [TrackVideoId] uniqueidentifier NOT NULL,
        [WatchedPercent] int NOT NULL,
        [CompletedUtc] datetime2 NULL,
        CONSTRAINT [PK_TrackVideoViews] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TrackVideoViews_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TrackVideoViews_TrackVideos_TrackVideoId] FOREIGN KEY ([TrackVideoId]) REFERENCES [jh].[TrackVideos] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[XpTransactions] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [Points] int NOT NULL,
        [Reason] nvarchar(30) NOT NULL,
        [SourceId] uniqueidentifier NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_XpTransactions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_XpTransactions_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[SquadTasks] (
        [Id] uniqueidentifier NOT NULL,
        [SprintId] uniqueidentifier NOT NULL,
        [AssigneeStudentId] uniqueidentifier NULL,
        [Title] nvarchar(150) NOT NULL,
        [Description] nvarchar(1000) NULL,
        [Status] nvarchar(30) NOT NULL,
        [StoryPoints] int NOT NULL,
        [SortOrder] int NOT NULL,
        [UpdatedUtc] datetime2 NOT NULL,
        [CompletedUtc] datetime2 NULL,
        CONSTRAINT [PK_SquadTasks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SquadTasks_Sprints_SprintId] FOREIGN KEY ([SprintId]) REFERENCES [jh].[Sprints] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SquadTasks_Students_AssigneeStudentId] FOREIGN KEY ([AssigneeStudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[LessonLinks] (
        [Id] uniqueidentifier NOT NULL,
        [LessonId] uniqueidentifier NOT NULL,
        [SchoolLessonId] uniqueidentifier NOT NULL,
        [CardHeadline] nvarchar(80) NOT NULL,
        [SchoolExample] nvarchar(200) NOT NULL,
        [BridgeText] nvarchar(300) NOT NULL,
        [GraphSpec] nvarchar(max) NULL,
        [BadgeId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_LessonLinks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_LessonLinks_Badges_BadgeId] FOREIGN KEY ([BadgeId]) REFERENCES [jh].[Badges] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_LessonLinks_Lessons_LessonId] FOREIGN KEY ([LessonId]) REFERENCES [jh].[Lessons] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_LessonLinks_SchoolLessons_SchoolLessonId] FOREIGN KEY ([SchoolLessonId]) REFERENCES [jh].[SchoolLessons] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[LessonProgress] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [LessonId] uniqueidentifier NOT NULL,
        [CurrentStep] nvarchar(30) NOT NULL,
        [SchoolLinkDone] bit NOT NULL,
        [VideoDone] bit NOT NULL,
        [TryItDone] bit NOT NULL,
        [QuizAttempts] int NOT NULL,
        [StartedUtc] datetime2 NOT NULL,
        [CompletedUtc] datetime2 NULL,
        CONSTRAINT [PK_LessonProgress] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_LessonProgress_Lessons_LessonId] FOREIGN KEY ([LessonId]) REFERENCES [jh].[Lessons] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_LessonProgress_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[LessonQuestions] (
        [Id] uniqueidentifier NOT NULL,
        [LessonId] uniqueidentifier NOT NULL,
        [Prompt] nvarchar(500) NOT NULL,
        [Options] nvarchar(max) NOT NULL,
        [CorrectOptionIndex] int NOT NULL,
        [HelpIfWrong] nvarchar(400) NOT NULL,
        [IsSchoolLinked] bit NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_LessonQuestions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_LessonQuestions_Lessons_LessonId] FOREIGN KEY ([LessonId]) REFERENCES [jh].[Lessons] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[DiscoveryAnswers] (
        [Id] uniqueidentifier NOT NULL,
        [InterviewId] uniqueidentifier NOT NULL,
        [OrderIndex] int NOT NULL,
        [QuestionText] nvarchar(500) NOT NULL,
        [QuestionSource] nvarchar(30) NOT NULL,
        [AnswerMode] nvarchar(30) NULL,
        [Transcript] nvarchar(4000) NULL,
        [AskedUtc] datetime2 NOT NULL,
        [AnsweredUtc] datetime2 NULL,
        CONSTRAINT [PK_DiscoveryAnswers] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_DiscoveryAnswers_DiscoveryInterviews_InterviewId] FOREIGN KEY ([InterviewId]) REFERENCES [jh].[DiscoveryInterviews] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[DiscoveryRecommendations] (
        [Id] uniqueidentifier NOT NULL,
        [InterviewId] uniqueidentifier NOT NULL,
        [TrackId] uniqueidentifier NOT NULL,
        [Rank] int NOT NULL,
        [MatchPercent] int NOT NULL,
        [Reason] nvarchar(300) NOT NULL,
        CONSTRAINT [PK_DiscoveryRecommendations] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_DiscoveryRecommendations_DiscoveryInterviews_InterviewId] FOREIGN KEY ([InterviewId]) REFERENCES [jh].[DiscoveryInterviews] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DiscoveryRecommendations_Tracks_TrackId] FOREIGN KEY ([TrackId]) REFERENCES [jh].[Tracks] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[SimulationAttempts] (
        [Id] uniqueidentifier NOT NULL,
        [JobApplicationId] uniqueidentifier NOT NULL,
        [AttemptNo] int NOT NULL,
        [ScorePercent] int NOT NULL,
        [Passed] bit NOT NULL,
        [AnswersJson] nvarchar(max) NOT NULL,
        [CompletedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_SimulationAttempts] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SimulationAttempts_JobApplications_JobApplicationId] FOREIGN KEY ([JobApplicationId]) REFERENCES [jh].[JobApplications] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE TABLE [jh].[SimulationCertificates] (
        [Id] uniqueidentifier NOT NULL,
        [SimulationAttemptId] uniqueidentifier NOT NULL,
        [CertificateCode] nvarchar(20) NOT NULL,
        [IssuedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_SimulationCertificates] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SimulationCertificates_SimulationAttempts_SimulationAttemptId] FOREIGN KEY ([SimulationAttemptId]) REFERENCES [jh].[SimulationAttempts] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_ActivityEvents_SchoolId_CreatedUtc] ON [jh].[ActivityEvents] ([SchoolId], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_ActivityEvents_StudentId_CreatedUtc] ON [jh].[ActivityEvents] ([StudentId], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Badges_Code] ON [jh].[Badges] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_DiscoveryAnswers_InterviewId_OrderIndex] ON [jh].[DiscoveryAnswers] ([InterviewId], [OrderIndex]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DiscoveryInterviews_StudentId] ON [jh].[DiscoveryInterviews] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_DiscoveryRecommendations_InterviewId_Rank] ON [jh].[DiscoveryRecommendations] ([InterviewId], [Rank]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_DiscoveryRecommendations_TrackId] ON [jh].[DiscoveryRecommendations] ([TrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_JobApplications_JobPostingId] ON [jh].[JobApplications] ([JobPostingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_JobApplications_StudentId_JobPostingId] ON [jh].[JobApplications] ([StudentId], [JobPostingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_JobPostings_TrackId] ON [jh].[JobPostings] ([TrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_LessonLinks_BadgeId] ON [jh].[LessonLinks] ([BadgeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_LessonLinks_LessonId_SchoolLessonId] ON [jh].[LessonLinks] ([LessonId], [SchoolLessonId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_LessonLinks_SchoolLessonId] ON [jh].[LessonLinks] ([SchoolLessonId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_LessonProgress_LessonId] ON [jh].[LessonProgress] ([LessonId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_LessonProgress_StudentId_LessonId] ON [jh].[LessonProgress] ([StudentId], [LessonId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_LessonQuestions_LessonId] ON [jh].[LessonQuestions] ([LessonId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Lessons_ModuleId] ON [jh].[Lessons] ([ModuleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_MentorAssignments_MentorId] ON [jh].[MentorAssignments] ([MentorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_MentorAssignments_StudentId] ON [jh].[MentorAssignments] ([StudentId]) WHERE [EndedUtc] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Mentors_TrackId] ON [jh].[Mentors] ([TrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Modules_TrackId] ON [jh].[Modules] ([TrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Parents_StudentId] ON [jh].[Parents] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_RecruitmentQuestions_JobPostingId] ON [jh].[RecruitmentQuestions] ([JobPostingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SimulationAttempts_JobApplicationId_AttemptNo] ON [jh].[SimulationAttempts] ([JobApplicationId], [AttemptNo]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SimulationCertificates_CertificateCode] ON [jh].[SimulationCertificates] ([CertificateCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SimulationCertificates_SimulationAttemptId] ON [jh].[SimulationCertificates] ([SimulationAttemptId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Sprints_SquadId] ON [jh].[Sprints] ([SquadId]) WHERE [Status] = N''Active''');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_SquadMembers_SquadId] ON [jh].[SquadMembers] ([SquadId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SquadMembers_StudentId] ON [jh].[SquadMembers] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Squads_SchoolId] ON [jh].[Squads] ([SchoolId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_SquadTasks_AssigneeStudentId] ON [jh].[SquadTasks] ([AssigneeStudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_SquadTasks_SprintId] ON [jh].[SquadTasks] ([SprintId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_StudentBadges_BadgeId] ON [jh].[StudentBadges] ([BadgeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StudentBadges_StudentId_BadgeId] ON [jh].[StudentBadges] ([StudentId], [BadgeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Students_ActiveTrackId] ON [jh].[Students] ([ActiveTrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_Students_SchoolId] ON [jh].[Students] ([SchoolId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Students_StudentRef] ON [jh].[Students] ([StudentRef]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_StudentTracks_StudentId] ON [jh].[StudentTracks] ([StudentId]) WHERE [Status] = N''Active''');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_StudentTracks_TrackId] ON [jh].[StudentTracks] ([TrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_TrackQuizAttempts_StudentId] ON [jh].[TrackQuizAttempts] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_TrackQuizAttempts_TrackId] ON [jh].[TrackQuizAttempts] ([TrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_TrackQuizQuestions_TrackId] ON [jh].[TrackQuizQuestions] ([TrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Tracks_Code] ON [jh].[Tracks] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_TrackVideos_TrackId] ON [jh].[TrackVideos] ([TrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TrackVideoViews_StudentId_TrackVideoId] ON [jh].[TrackVideoViews] ([StudentId], [TrackVideoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE INDEX [IX_TrackVideoViews_TrackVideoId] ON [jh].[TrackVideoViews] ([TrackVideoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Users_Email] ON [jh].[Users] ([Email]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_XpTransactions_StudentId_Reason_SourceId] ON [jh].[XpTransactions] ([StudentId], [Reason], [SourceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015162734_InitialSchema'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261015162734_InitialSchema', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015202532_AddRefreshTokens'
)
BEGIN
    CREATE TABLE [jh].[RefreshTokens] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [TokenHash] nvarchar(64) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [ExpiresUtc] datetime2 NOT NULL,
        [RevokedUtc] datetime2 NULL,
        CONSTRAINT [PK_RefreshTokens] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RefreshTokens_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [jh].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015202532_AddRefreshTokens'
)
BEGIN
    CREATE UNIQUE INDEX [IX_RefreshTokens_TokenHash] ON [jh].[RefreshTokens] ([TokenHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015202532_AddRefreshTokens'
)
BEGIN
    CREATE INDEX [IX_RefreshTokens_UserId] ON [jh].[RefreshTokens] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015202532_AddRefreshTokens'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261015202532_AddRefreshTokens', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015203825_AddActivationAndSignup'
)
BEGIN
    DECLARE @var sysname;
    SELECT @var = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[jh].[Users]') AND [c].[name] = N'PasswordHash');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [jh].[Users] DROP CONSTRAINT [' + @var + '];');
    ALTER TABLE [jh].[Users] ALTER COLUMN [PasswordHash] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015203825_AddActivationAndSignup'
)
BEGIN
    ALTER TABLE [jh].[Users] ADD [Phone] nvarchar(20) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015203825_AddActivationAndSignup'
)
BEGIN
    ALTER TABLE [jh].[Users] ADD [Status] nvarchar(30) NOT NULL DEFAULT N'Active';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015203825_AddActivationAndSignup'
)
BEGIN
    EXEC(N'UPDATE [jh].[Users] SET [Status] = CASE WHEN [IsActive] = 1 THEN N''Active'' ELSE N''PendingActivation'' END;');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015203825_AddActivationAndSignup'
)
BEGIN
    DECLARE @var1 sysname;
    SELECT @var1 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[jh].[Users]') AND [c].[name] = N'IsActive');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [jh].[Users] DROP CONSTRAINT [' + @var1 + '];');
    ALTER TABLE [jh].[Users] DROP COLUMN [IsActive];
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015203825_AddActivationAndSignup'
)
BEGIN
    DECLARE @var2 sysname;
    SELECT @var2 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[jh].[Students]') AND [c].[name] = N'SchoolId');
    IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [jh].[Students] DROP CONSTRAINT [' + @var2 + '];');
    ALTER TABLE [jh].[Students] ALTER COLUMN [SchoolId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015203825_AddActivationAndSignup'
)
BEGIN
    DECLARE @var3 sysname;
    SELECT @var3 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[jh].[Students]') AND [c].[name] = N'Grade');
    IF @var3 IS NOT NULL EXEC(N'ALTER TABLE [jh].[Students] DROP CONSTRAINT [' + @var3 + '];');
    ALTER TABLE [jh].[Students] ALTER COLUMN [Grade] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015203825_AddActivationAndSignup'
)
BEGIN
    DECLARE @var4 sysname;
    SELECT @var4 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[jh].[Students]') AND [c].[name] = N'ClassName');
    IF @var4 IS NOT NULL EXEC(N'ALTER TABLE [jh].[Students] DROP CONSTRAINT [' + @var4 + '];');
    ALTER TABLE [jh].[Students] ALTER COLUMN [ClassName] nvarchar(10) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015203825_AddActivationAndSignup'
)
BEGIN
    DECLARE @var5 sysname;
    SELECT @var5 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[jh].[ActivityEvents]') AND [c].[name] = N'SchoolId');
    IF @var5 IS NOT NULL EXEC(N'ALTER TABLE [jh].[ActivityEvents] DROP CONSTRAINT [' + @var5 + '];');
    ALTER TABLE [jh].[ActivityEvents] ALTER COLUMN [SchoolId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015203825_AddActivationAndSignup'
)
BEGIN
    CREATE TABLE [jh].[ActivationInvites] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [Code] nvarchar(6) NOT NULL,
        [LinkToken] nvarchar(100) NOT NULL,
        [ExpiresUtc] datetime2 NOT NULL,
        [UsedUtc] datetime2 NULL,
        CONSTRAINT [PK_ActivationInvites] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ActivationInvites_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015203825_AddActivationAndSignup'
)
BEGIN
    CREATE TABLE [jh].[OneTimeCodes] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [Kind] nvarchar(30) NOT NULL,
        [SecretHash] nvarchar(64) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [ExpiresUtc] datetime2 NOT NULL,
        [ConsumedUtc] datetime2 NULL,
        [FailedAttempts] int NOT NULL,
        CONSTRAINT [PK_OneTimeCodes] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_OneTimeCodes_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [jh].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015203825_AddActivationAndSignup'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ActivationInvites_Code] ON [jh].[ActivationInvites] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015203825_AddActivationAndSignup'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ActivationInvites_LinkToken] ON [jh].[ActivationInvites] ([LinkToken]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015203825_AddActivationAndSignup'
)
BEGIN
    CREATE INDEX [IX_ActivationInvites_StudentId] ON [jh].[ActivationInvites] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015203825_AddActivationAndSignup'
)
BEGIN
    CREATE INDEX [IX_OneTimeCodes_SecretHash] ON [jh].[OneTimeCodes] ([SecretHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015203825_AddActivationAndSignup'
)
BEGIN
    CREATE INDEX [IX_OneTimeCodes_UserId_Kind] ON [jh].[OneTimeCodes] ([UserId], [Kind]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015203825_AddActivationAndSignup'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261015203825_AddActivationAndSignup', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016112949_AddTrackLevels'
)
BEGIN
    ALTER TABLE [jh].[StudentTracks] ADD [Level] nvarchar(30) NOT NULL DEFAULT N'Beginner';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016112949_AddTrackLevels'
)
BEGIN
    ALTER TABLE [jh].[Lessons] ADD [Level] nvarchar(30) NOT NULL DEFAULT N'Beginner';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016112949_AddTrackLevels'
)
BEGIN
    ALTER TABLE [jh].[DiscoveryRecommendations] ADD [Level] nvarchar(30) NOT NULL DEFAULT N'Beginner';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016112949_AddTrackLevels'
)
BEGIN
    ALTER TABLE [jh].[DiscoveryRecommendations] ADD [LevelReason] nvarchar(300) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016112949_AddTrackLevels'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261016112949_AddTrackLevels', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016184830_AddDiscoveryPaths'
)
BEGIN
    DROP INDEX [IX_StudentTracks_StudentId] ON [jh].[StudentTracks];
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016184830_AddDiscoveryPaths'
)
BEGIN
    ALTER TABLE [jh].[DiscoveryInterviews] ADD [ChosenTrackId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016184830_AddDiscoveryPaths'
)
BEGIN
    ALTER TABLE [jh].[DiscoveryInterviews] ADD [Path] nvarchar(30) NOT NULL DEFAULT N'Unsure';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016184830_AddDiscoveryPaths'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_StudentTracks_StudentId_TrackId] ON [jh].[StudentTracks] ([StudentId], [TrackId]) WHERE [Status] = N''Active''');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016184830_AddDiscoveryPaths'
)
BEGIN
    CREATE INDEX [IX_DiscoveryInterviews_ChosenTrackId] ON [jh].[DiscoveryInterviews] ([ChosenTrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016184830_AddDiscoveryPaths'
)
BEGIN
    ALTER TABLE [jh].[DiscoveryInterviews] ADD CONSTRAINT [FK_DiscoveryInterviews_Tracks_ChosenTrackId] FOREIGN KEY ([ChosenTrackId]) REFERENCES [jh].[Tracks] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261016184830_AddDiscoveryPaths'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261016184830_AddDiscoveryPaths', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020133825_AddSquadWorkLinks'
)
BEGIN
    CREATE TABLE [jh].[SquadWorkLinks] (
        [Id] uniqueidentifier NOT NULL,
        [SquadId] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [Kind] nvarchar(30) NOT NULL,
        [Url] nvarchar(500) NOT NULL,
        [UpdatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_SquadWorkLinks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SquadWorkLinks_Squads_SquadId] FOREIGN KEY ([SquadId]) REFERENCES [jh].[Squads] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SquadWorkLinks_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020133825_AddSquadWorkLinks'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SquadWorkLinks_SquadId_StudentId_Kind] ON [jh].[SquadWorkLinks] ([SquadId], [StudentId], [Kind]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020133825_AddSquadWorkLinks'
)
BEGIN
    CREATE INDEX [IX_SquadWorkLinks_StudentId] ON [jh].[SquadWorkLinks] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020133825_AddSquadWorkLinks'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261020133825_AddSquadWorkLinks', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020214645_AddSquadMonitor'
)
BEGIN
    ALTER TABLE [jh].[Squads] ADD [MonitorId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020214645_AddSquadMonitor'
)
BEGIN
    CREATE INDEX [IX_Squads_MonitorId] ON [jh].[Squads] ([MonitorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020214645_AddSquadMonitor'
)
BEGIN
    ALTER TABLE [jh].[Squads] ADD CONSTRAINT [FK_Squads_Mentors_MonitorId] FOREIGN KEY ([MonitorId]) REFERENCES [jh].[Mentors] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020214645_AddSquadMonitor'
)
BEGIN
    UPDATE s SET MonitorId = m.Id
    FROM jh.Squads AS s
    CROSS APPLY (SELECT TOP 1 x.Id FROM jh.Mentors AS x WHERE x.IsActive = 1 ORDER BY CHECKSUM(NEWID(), s.Id)) AS m
    WHERE s.MonitorId IS NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020214645_AddSquadMonitor'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261020214645_AddSquadMonitor', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020220817_AddStudentGender'
)
BEGIN
    ALTER TABLE [jh].[Students] ADD [Gender] nvarchar(30) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020220817_AddStudentGender'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261020220817_AddStudentGender', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020225522_MentorPerTrackAndSessions'
)
BEGIN
    DROP INDEX [IX_MentorAssignments_StudentId] ON [jh].[MentorAssignments];
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020225522_MentorPerTrackAndSessions'
)
BEGIN
    ALTER TABLE [jh].[MentorAssignments] ADD [TrackId] uniqueidentifier NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020225522_MentorPerTrackAndSessions'
)
BEGIN
    UPDATE a SET TrackId = m.TrackId
    FROM jh.MentorAssignments AS a
    JOIN jh.Mentors AS m ON m.Id = a.MentorId;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020225522_MentorPerTrackAndSessions'
)
BEGIN
    CREATE TABLE [jh].[MentorSessions] (
        [Id] uniqueidentifier NOT NULL,
        [MentorId] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [Type] nvarchar(30) NOT NULL,
        [StartsUtc] datetime2 NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [CancelledUtc] datetime2 NULL,
        CONSTRAINT [PK_MentorSessions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MentorSessions_Mentors_MentorId] FOREIGN KEY ([MentorId]) REFERENCES [jh].[Mentors] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MentorSessions_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020225522_MentorPerTrackAndSessions'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_MentorAssignments_StudentId_TrackId] ON [jh].[MentorAssignments] ([StudentId], [TrackId]) WHERE [EndedUtc] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020225522_MentorPerTrackAndSessions'
)
BEGIN
    CREATE INDEX [IX_MentorAssignments_TrackId] ON [jh].[MentorAssignments] ([TrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020225522_MentorPerTrackAndSessions'
)
BEGIN
    CREATE INDEX [IX_MentorSessions_MentorId_StartsUtc] ON [jh].[MentorSessions] ([MentorId], [StartsUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020225522_MentorPerTrackAndSessions'
)
BEGIN
    CREATE INDEX [IX_MentorSessions_StudentId_StartsUtc] ON [jh].[MentorSessions] ([StudentId], [StartsUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020225522_MentorPerTrackAndSessions'
)
BEGIN
    ALTER TABLE [jh].[MentorAssignments] ADD CONSTRAINT [FK_MentorAssignments_Tracks_TrackId] FOREIGN KEY ([TrackId]) REFERENCES [jh].[Tracks] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020225522_MentorPerTrackAndSessions'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261020225522_MentorPerTrackAndSessions', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020232017_SquadLevelAndManyLinks'
)
BEGIN
    DROP INDEX [IX_SquadWorkLinks_SquadId_StudentId_Kind] ON [jh].[SquadWorkLinks];
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020232017_SquadLevelAndManyLinks'
)
BEGIN
    ALTER TABLE [jh].[Squads] ADD [Level] nvarchar(30) NOT NULL DEFAULT N'Beginner';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020232017_SquadLevelAndManyLinks'
)
BEGIN
    CREATE INDEX [IX_SquadWorkLinks_SquadId_StudentId] ON [jh].[SquadWorkLinks] ([SquadId], [StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020232017_SquadLevelAndManyLinks'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261020232017_SquadLevelAndManyLinks', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020233943_ProjectReviewAndMentorAccounts'
)
BEGIN
    DROP INDEX [IX_SquadMembers_StudentId] ON [jh].[SquadMembers];
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020233943_ProjectReviewAndMentorAccounts'
)
BEGIN
    ALTER TABLE [jh].[Squads] ADD [CompletedUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020233943_ProjectReviewAndMentorAccounts'
)
BEGIN
    ALTER TABLE [jh].[Squads] ADD [ProjectStatus] nvarchar(30) NOT NULL DEFAULT N'InProgress';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020233943_ProjectReviewAndMentorAccounts'
)
BEGIN
    ALTER TABLE [jh].[SquadMembers] ADD [LeftUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020233943_ProjectReviewAndMentorAccounts'
)
BEGIN
    ALTER TABLE [jh].[SquadMembers] ADD [SubmittedUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020233943_ProjectReviewAndMentorAccounts'
)
BEGIN
    CREATE TABLE [jh].[SquadReviews] (
        [Id] uniqueidentifier NOT NULL,
        [SquadId] uniqueidentifier NOT NULL,
        [MentorId] uniqueidentifier NOT NULL,
        [Decision] nvarchar(30) NOT NULL,
        [Feedback] nvarchar(2000) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_SquadReviews] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SquadReviews_Mentors_MentorId] FOREIGN KEY ([MentorId]) REFERENCES [jh].[Mentors] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SquadReviews_Squads_SquadId] FOREIGN KEY ([SquadId]) REFERENCES [jh].[Squads] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020233943_ProjectReviewAndMentorAccounts'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_SquadMembers_StudentId] ON [jh].[SquadMembers] ([StudentId]) WHERE [LeftUtc] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020233943_ProjectReviewAndMentorAccounts'
)
BEGIN
    CREATE INDEX [IX_SquadReviews_MentorId] ON [jh].[SquadReviews] ([MentorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020233943_ProjectReviewAndMentorAccounts'
)
BEGIN
    CREATE INDEX [IX_SquadReviews_SquadId_CreatedUtc] ON [jh].[SquadReviews] ([SquadId], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020233943_ProjectReviewAndMentorAccounts'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261020233943_ProjectReviewAndMentorAccounts', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261021125659_AddCourseLevels'
)
BEGIN
    ALTER TABLE [jh].[Modules] ADD [IconKey] nvarchar(40) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261021125659_AddCourseLevels'
)
BEGIN
    ALTER TABLE [jh].[Modules] ADD [Summary] nvarchar(300) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261021125659_AddCourseLevels'
)
BEGIN
    CREATE TABLE [jh].[LevelExamAttempts] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [ModuleId] uniqueidentifier NOT NULL,
        [Level] nvarchar(30) NOT NULL,
        [Score] int NOT NULL,
        [Total] int NOT NULL,
        [Passed] bit NOT NULL,
        [SubmittedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_LevelExamAttempts] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_LevelExamAttempts_Modules_ModuleId] FOREIGN KEY ([ModuleId]) REFERENCES [jh].[Modules] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_LevelExamAttempts_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261021125659_AddCourseLevels'
)
BEGIN
    CREATE INDEX [IX_LevelExamAttempts_ModuleId] ON [jh].[LevelExamAttempts] ([ModuleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261021125659_AddCourseLevels'
)
BEGIN
    CREATE INDEX [IX_LevelExamAttempts_StudentId_ModuleId_Level] ON [jh].[LevelExamAttempts] ([StudentId], [ModuleId], [Level]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261021125659_AddCourseLevels'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261021125659_AddCourseLevels', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261021130958_LongerLessonConcept'
)
BEGIN
    DECLARE @var6 sysname;
    SELECT @var6 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[jh].[Lessons]') AND [c].[name] = N'Concept');
    IF @var6 IS NOT NULL EXEC(N'ALTER TABLE [jh].[Lessons] DROP CONSTRAINT [' + @var6 + '];');
    ALTER TABLE [jh].[Lessons] ALTER COLUMN [Concept] nvarchar(200) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261021130958_LongerLessonConcept'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261021130958_LongerLessonConcept', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261021202314_AddAssistantConversations'
)
BEGIN
    CREATE TABLE [jh].[AssistantConversations] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [Title] nvarchar(80) NOT NULL,
        [StartedUtc] datetime2 NOT NULL,
        [LastMessageUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_AssistantConversations] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AssistantConversations_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261021202314_AddAssistantConversations'
)
BEGIN
    CREATE TABLE [jh].[AssistantMessages] (
        [Id] uniqueidentifier NOT NULL,
        [ConversationId] uniqueidentifier NOT NULL,
        [OrderIndex] int NOT NULL,
        [Role] nvarchar(30) NOT NULL,
        [Text] nvarchar(2000) NOT NULL,
        [Source] nvarchar(30) NULL,
        [Topic] nvarchar(30) NULL,
        [PromptVersion] nvarchar(60) NULL,
        [ModelId] nvarchar(80) NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_AssistantMessages] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AssistantMessages_AssistantConversations_ConversationId] FOREIGN KEY ([ConversationId]) REFERENCES [jh].[AssistantConversations] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261021202314_AddAssistantConversations'
)
BEGIN
    CREATE INDEX [IX_AssistantConversations_StudentId_LastMessageUtc] ON [jh].[AssistantConversations] ([StudentId], [LastMessageUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261021202314_AddAssistantConversations'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AssistantMessages_ConversationId_OrderIndex] ON [jh].[AssistantMessages] ([ConversationId], [OrderIndex]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261021202314_AddAssistantConversations'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261021202314_AddAssistantConversations', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261021211057_UpdateDatabaseSchema'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261021211057_UpdateDatabaseSchema', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261022121312_SquadSeatsAndChat'
)
BEGIN
    ALTER TABLE [jh].[Squads] ADD [ProjectRevealedUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261022121312_SquadSeatsAndChat'
)
BEGIN
    ALTER TABLE [jh].[Squads] ADD [Seats] nvarchar(200) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261022121312_SquadSeatsAndChat'
)
BEGIN
    UPDATE [jh].[Squads] SET [ProjectRevealedUtc] = SYSUTCDATETIME() WHERE [ProjectRevealedUtc] IS NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261022121312_SquadSeatsAndChat'
)
BEGIN
    CREATE TABLE [jh].[SquadChatMessages] (
        [Id] uniqueidentifier NOT NULL,
        [SquadId] uniqueidentifier NOT NULL,
        [SenderId] uniqueidentifier NOT NULL,
        [RecipientId] uniqueidentifier NULL,
        [Body] nvarchar(1000) NOT NULL,
        [SentUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_SquadChatMessages] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SquadChatMessages_Squads_SquadId] FOREIGN KEY ([SquadId]) REFERENCES [jh].[Squads] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261022121312_SquadSeatsAndChat'
)
BEGIN
    CREATE TABLE [jh].[SquadChatReads] (
        [Id] uniqueidentifier NOT NULL,
        [SquadId] uniqueidentifier NOT NULL,
        [ReaderId] uniqueidentifier NOT NULL,
        [PartnerId] uniqueidentifier NOT NULL,
        [LastReadUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_SquadChatReads] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SquadChatReads_Squads_SquadId] FOREIGN KEY ([SquadId]) REFERENCES [jh].[Squads] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261022121312_SquadSeatsAndChat'
)
BEGIN
    CREATE INDEX [IX_SquadChatMessages_SquadId_RecipientId_SentUtc] ON [jh].[SquadChatMessages] ([SquadId], [RecipientId], [SentUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261022121312_SquadSeatsAndChat'
)
BEGIN
    CREATE INDEX [IX_SquadChatMessages_SquadId_SenderId_SentUtc] ON [jh].[SquadChatMessages] ([SquadId], [SenderId], [SentUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261022121312_SquadSeatsAndChat'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SquadChatReads_SquadId_ReaderId_PartnerId] ON [jh].[SquadChatReads] ([SquadId], [ReaderId], [PartnerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261022121312_SquadSeatsAndChat'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261022121312_SquadSeatsAndChat', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023132306_AddTeachers'
)
BEGIN
    CREATE TABLE [jh].[Teachers] (
        [Id] uniqueidentifier NOT NULL,
        [SchoolId] uniqueidentifier NOT NULL,
        [Subjects] nvarchar(100) NOT NULL,
        [Grades] nvarchar(40) NOT NULL,
        CONSTRAINT [PK_Teachers] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Teachers_Schools_SchoolId] FOREIGN KEY ([SchoolId]) REFERENCES [jh].[Schools] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Teachers_Users_Id] FOREIGN KEY ([Id]) REFERENCES [jh].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023132306_AddTeachers'
)
BEGIN
    CREATE INDEX [IX_Teachers_SchoolId] ON [jh].[Teachers] ([SchoolId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023132306_AddTeachers'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261023132306_AddTeachers', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023195801_AddPlatformSettings'
)
BEGIN
    CREATE TABLE [jh].[PlatformSettings] (
        [Id] uniqueidentifier NOT NULL,
        [PlatformName] nvarchar(80) NOT NULL,
        [SupportEmail] nvarchar(256) NOT NULL,
        [TimeZone] nvarchar(60) NOT NULL,
        [MaintenanceMode] bit NOT NULL,
        [AllowStudentRegistration] bit NOT NULL,
        [EmailNotifications] bit NOT NULL,
        [UpdatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_PlatformSettings] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023195801_AddPlatformSettings'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261023195801_AddPlatformSettings', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023200955_AddTeaching'
)
BEGIN
    CREATE TABLE [jh].[SchoolClasses] (
        [Id] uniqueidentifier NOT NULL,
        [SchoolId] uniqueidentifier NOT NULL,
        [Grade] int NOT NULL,
        [Name] nvarchar(10) NOT NULL,
        [JoinCode] nvarchar(6) NOT NULL,
        [AutoAccept] bit NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_SchoolClasses] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SchoolClasses_Schools_SchoolId] FOREIGN KEY ([SchoolId]) REFERENCES [jh].[Schools] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023200955_AddTeaching'
)
BEGIN
    CREATE TABLE [jh].[Assignments] (
        [Id] uniqueidentifier NOT NULL,
        [ClassId] uniqueidentifier NOT NULL,
        [TeacherId] uniqueidentifier NOT NULL,
        [Subject] nvarchar(30) NOT NULL,
        [Title] nvarchar(150) NOT NULL,
        [Instructions] nvarchar(4000) NULL,
        [OpenUtc] datetime2 NOT NULL,
        [DueUtc] datetime2 NOT NULL,
        [MaxPoints] int NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Assignments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Assignments_SchoolClasses_ClassId] FOREIGN KEY ([ClassId]) REFERENCES [jh].[SchoolClasses] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Assignments_Teachers_TeacherId] FOREIGN KEY ([TeacherId]) REFERENCES [jh].[Teachers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023200955_AddTeaching'
)
BEGIN
    CREATE TABLE [jh].[ClassMemberships] (
        [Id] uniqueidentifier NOT NULL,
        [ClassId] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [RequestedUtc] datetime2 NOT NULL,
        [DecidedUtc] datetime2 NULL,
        CONSTRAINT [PK_ClassMemberships] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ClassMemberships_SchoolClasses_ClassId] FOREIGN KEY ([ClassId]) REFERENCES [jh].[SchoolClasses] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ClassMemberships_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023200955_AddTeaching'
)
BEGIN
    CREATE TABLE [jh].[LessonPlanItems] (
        [Id] uniqueidentifier NOT NULL,
        [ClassId] uniqueidentifier NOT NULL,
        [TeacherId] uniqueidentifier NOT NULL,
        [Subject] nvarchar(30) NOT NULL,
        [WeekStart] date NOT NULL,
        [Title] nvarchar(150) NOT NULL,
        [Notes] nvarchar(500) NULL,
        CONSTRAINT [PK_LessonPlanItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_LessonPlanItems_SchoolClasses_ClassId] FOREIGN KEY ([ClassId]) REFERENCES [jh].[SchoolClasses] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_LessonPlanItems_Teachers_TeacherId] FOREIGN KEY ([TeacherId]) REFERENCES [jh].[Teachers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023200955_AddTeaching'
)
BEGIN
    CREATE TABLE [jh].[StudentQuestions] (
        [Id] uniqueidentifier NOT NULL,
        [ClassId] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [Text] nvarchar(1000) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [AnsweredById] uniqueidentifier NULL,
        [Answer] nvarchar(2000) NULL,
        [AnsweredUtc] datetime2 NULL,
        CONSTRAINT [PK_StudentQuestions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_StudentQuestions_SchoolClasses_ClassId] FOREIGN KEY ([ClassId]) REFERENCES [jh].[SchoolClasses] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentQuestions_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentQuestions_Teachers_AnsweredById] FOREIGN KEY ([AnsweredById]) REFERENCES [jh].[Teachers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023200955_AddTeaching'
)
BEGIN
    CREATE TABLE [jh].[AssignmentSubmissions] (
        [Id] uniqueidentifier NOT NULL,
        [AssignmentId] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [Answer] nvarchar(4000) NOT NULL,
        [SubmittedUtc] datetime2 NOT NULL,
        [Score] decimal(7,2) NULL,
        [Feedback] nvarchar(2000) NULL,
        [GradedUtc] datetime2 NULL,
        CONSTRAINT [PK_AssignmentSubmissions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AssignmentSubmissions_Assignments_AssignmentId] FOREIGN KEY ([AssignmentId]) REFERENCES [jh].[Assignments] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AssignmentSubmissions_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023200955_AddTeaching'
)
BEGIN
    CREATE INDEX [IX_Assignments_ClassId] ON [jh].[Assignments] ([ClassId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023200955_AddTeaching'
)
BEGIN
    CREATE INDEX [IX_Assignments_TeacherId] ON [jh].[Assignments] ([TeacherId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023200955_AddTeaching'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AssignmentSubmissions_AssignmentId_StudentId] ON [jh].[AssignmentSubmissions] ([AssignmentId], [StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023200955_AddTeaching'
)
BEGIN
    CREATE INDEX [IX_AssignmentSubmissions_StudentId] ON [jh].[AssignmentSubmissions] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023200955_AddTeaching'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ClassMemberships_ClassId_StudentId] ON [jh].[ClassMemberships] ([ClassId], [StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023200955_AddTeaching'
)
BEGIN
    CREATE INDEX [IX_ClassMemberships_StudentId] ON [jh].[ClassMemberships] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023200955_AddTeaching'
)
BEGIN
    CREATE INDEX [IX_LessonPlanItems_ClassId_WeekStart] ON [jh].[LessonPlanItems] ([ClassId], [WeekStart]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023200955_AddTeaching'
)
BEGIN
    CREATE INDEX [IX_LessonPlanItems_TeacherId] ON [jh].[LessonPlanItems] ([TeacherId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023200955_AddTeaching'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SchoolClasses_JoinCode] ON [jh].[SchoolClasses] ([JoinCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023200955_AddTeaching'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SchoolClasses_SchoolId_Grade_Name] ON [jh].[SchoolClasses] ([SchoolId], [Grade], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023200955_AddTeaching'
)
BEGIN
    CREATE INDEX [IX_StudentQuestions_AnsweredById] ON [jh].[StudentQuestions] ([AnsweredById]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023200955_AddTeaching'
)
BEGIN
    CREATE INDEX [IX_StudentQuestions_ClassId] ON [jh].[StudentQuestions] ([ClassId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023200955_AddTeaching'
)
BEGIN
    CREATE INDEX [IX_StudentQuestions_StudentId] ON [jh].[StudentQuestions] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261023200955_AddTeaching'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261023200955_AddTeaching', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    ALTER TABLE [jh].[Users] ADD [CustomRoleId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    ALTER TABLE [jh].[MentorSessions] ADD [Agenda] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    ALTER TABLE [jh].[MentorSessions] ADD [FollowUpPoints] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    ALTER TABLE [jh].[MentorSessions] ADD [IsNoShow] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    ALTER TABLE [jh].[MentorSessions] ADD [LearningGoals] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    ALTER TABLE [jh].[MentorSessions] ADD [MeetingLink] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    ALTER TABLE [jh].[MentorSessions] ADD [MentorNotes] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    ALTER TABLE [jh].[MentorSessions] ADD [Topic] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    ALTER TABLE [jh].[Mentors] ADD [BookingWindowWeeks] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    ALTER TABLE [jh].[Mentors] ADD [MeetingLink] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    ALTER TABLE [jh].[Mentors] ADD [MentoringLevel] nvarchar(30) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE TABLE [jh].[CurriculumLessons] (
        [Id] uniqueidentifier NOT NULL,
        [UnitId] uniqueidentifier NOT NULL,
        [TitleAr] nvarchar(200) NOT NULL,
        [TitleEn] nvarchar(200) NOT NULL,
        [SummaryAr] nvarchar(1000) NULL,
        [SummaryEn] nvarchar(1000) NULL,
        [OrderIndex] int NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_CurriculumLessons] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE TABLE [jh].[CurriculumProblems] (
        [Id] uniqueidentifier NOT NULL,
        [LessonId] uniqueidentifier NOT NULL,
        [TitleAr] nvarchar(200) NOT NULL,
        [TitleEn] nvarchar(200) NOT NULL,
        [StatementAr] nvarchar(4000) NOT NULL,
        [StatementEn] nvarchar(4000) NOT NULL,
        [Difficulty] nvarchar(30) NOT NULL,
        [Topic] nvarchar(100) NOT NULL,
        [StepsJson] nvarchar(max) NOT NULL,
        [Answer] nvarchar(500) NOT NULL,
        [AcceptedFormatsJson] nvarchar(max) NOT NULL,
        [HintsJson] nvarchar(max) NOT NULL,
        [SimulationType] nvarchar(50) NULL,
        [SimulationParamsJson] nvarchar(max) NULL,
        [OrderIndex] int NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_CurriculumProblems] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE TABLE [jh].[CurriculumUnits] (
        [Id] uniqueidentifier NOT NULL,
        [TeacherId] uniqueidentifier NULL,
        [Subject] nvarchar(50) NOT NULL,
        [Grade] int NOT NULL,
        [TitleAr] nvarchar(200) NOT NULL,
        [TitleEn] nvarchar(200) NOT NULL,
        [DescriptionAr] nvarchar(1000) NULL,
        [DescriptionEn] nvarchar(1000) NULL,
        [OrderIndex] int NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_CurriculumUnits] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE TABLE [jh].[DirectMessages] (
        [Id] uniqueidentifier NOT NULL,
        [SenderId] uniqueidentifier NOT NULL,
        [RecipientId] uniqueidentifier NOT NULL,
        [SenderRole] nvarchar(20) NOT NULL,
        [Text] nvarchar(2000) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [ReadUtc] datetime2 NULL,
        CONSTRAINT [PK_DirectMessages] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE TABLE [jh].[MentorSlots] (
        [Id] uniqueidentifier NOT NULL,
        [MentorId] uniqueidentifier NOT NULL,
        [DayOfWeek] nvarchar(30) NOT NULL,
        [StartTime] nvarchar(10) NOT NULL,
        CONSTRAINT [PK_MentorSlots] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE TABLE [jh].[Notifications] (
        [Id] uniqueidentifier NOT NULL,
        [RecipientId] uniqueidentifier NOT NULL,
        [Type] nvarchar(30) NOT NULL,
        [Link] nvarchar(300) NULL,
        [ExtraText] nvarchar(1000) NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [ReadUtc] datetime2 NULL,
        CONSTRAINT [PK_Notifications] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE TABLE [jh].[RolePermissions] (
        [Id] uniqueidentifier NOT NULL,
        [RoleId] uniqueidentifier NOT NULL,
        [Area] nvarchar(60) NOT NULL,
        [CanView] bit NOT NULL,
        [CanEdit] bit NOT NULL,
        [CanDelete] bit NOT NULL,
        CONSTRAINT [PK_RolePermissions] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE TABLE [jh].[Roles] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Description] nvarchar(300) NOT NULL,
        [IsSystemRole] bit NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Roles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE TABLE [jh].[SessionFeedbacks] (
        [Id] uniqueidentifier NOT NULL,
        [SessionId] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [MentorId] uniqueidentifier NOT NULL,
        [Rating] int NOT NULL,
        [Comment] nvarchar(1000) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_SessionFeedbacks] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE TABLE [jh].[StudentProblemAttempts] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [ProblemId] uniqueidentifier NOT NULL,
        [StepsJson] nvarchar(max) NOT NULL,
        [ErrorStep] int NULL,
        [Score] int NOT NULL,
        [TimeSeconds] int NOT NULL,
        [AttemptedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_StudentProblemAttempts] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE INDEX [IX_CurriculumLessons_UnitId_OrderIndex] ON [jh].[CurriculumLessons] ([UnitId], [OrderIndex]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE INDEX [IX_CurriculumProblems_LessonId_OrderIndex] ON [jh].[CurriculumProblems] ([LessonId], [OrderIndex]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE INDEX [IX_CurriculumUnits_Subject_Grade_OrderIndex] ON [jh].[CurriculumUnits] ([Subject], [Grade], [OrderIndex]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE INDEX [IX_DirectMessages_RecipientId_ReadUtc] ON [jh].[DirectMessages] ([RecipientId], [ReadUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE INDEX [IX_DirectMessages_SenderId_RecipientId_CreatedUtc] ON [jh].[DirectMessages] ([SenderId], [RecipientId], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE INDEX [IX_MentorSlots_MentorId_DayOfWeek_StartTime] ON [jh].[MentorSlots] ([MentorId], [DayOfWeek], [StartTime]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE INDEX [IX_Notifications_RecipientId_CreatedUtc] ON [jh].[Notifications] ([RecipientId], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE INDEX [IX_Notifications_RecipientId_ReadUtc] ON [jh].[Notifications] ([RecipientId], [ReadUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE UNIQUE INDEX [IX_RolePermissions_RoleId_Area] ON [jh].[RolePermissions] ([RoleId], [Area]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Roles_Name] ON [jh].[Roles] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE INDEX [IX_SessionFeedbacks_MentorId] ON [jh].[SessionFeedbacks] ([MentorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SessionFeedbacks_SessionId] ON [jh].[SessionFeedbacks] ([SessionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    CREATE INDEX [IX_StudentProblemAttempts_StudentId_ProblemId] ON [jh].[StudentProblemAttempts] ([StudentId], [ProblemId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024123245_AddGapsSupport'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261024123245_AddGapsSupport', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024142233_AddNotificationTexts'
)
BEGIN
    ALTER TABLE [jh].[Notifications] ADD [TextAr] nvarchar(1000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024142233_AddNotificationTexts'
)
BEGIN
    ALTER TABLE [jh].[Notifications] ADD [TextEn] nvarchar(1000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261024142233_AddNotificationTexts'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261024142233_AddNotificationTexts', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025002819_AddAdminReviewNotes'
)
BEGIN

    IF OBJECT_ID(N'[jh].[Announcements]', N'U') IS NOT NULL AND COL_LENGTH(N'jh.Announcements', N'Audience') IS NULL
    BEGIN
        EXEC sp_rename N'jh.Announcements', N'Announcements_Archive';
        IF OBJECT_ID(N'[jh].[PK_Announcements]', N'PK') IS NOT NULL EXEC sp_rename N'jh.PK_Announcements', N'PK_Announcements_Archive', N'OBJECT';
    END
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025002819_AddAdminReviewNotes'
)
BEGIN
    CREATE TABLE [jh].[Announcements] (
        [Id] uniqueidentifier NOT NULL,
        [Title] nvarchar(150) NOT NULL,
        [Body] nvarchar(4000) NOT NULL,
        [Audience] nvarchar(30) NOT NULL,
        [TrackId] uniqueidentifier NULL,
        [IsPinned] bit NOT NULL,
        [ExpiresUtc] datetime2 NULL,
        [CreatedById] uniqueidentifier NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [UpdatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Announcements] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Announcements_Tracks_TrackId] FOREIGN KEY ([TrackId]) REFERENCES [jh].[Tracks] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025002819_AddAdminReviewNotes'
)
BEGIN
    CREATE TABLE [jh].[MentorChangeRequests] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [TrackId] uniqueidentifier NOT NULL,
        [CurrentMentorId] uniqueidentifier NULL,
        [RequestedMentorId] uniqueidentifier NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [DecidedUtc] datetime2 NULL,
        [Reason] nvarchar(500) NULL,
        CONSTRAINT [PK_MentorChangeRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MentorChangeRequests_Mentors_CurrentMentorId] FOREIGN KEY ([CurrentMentorId]) REFERENCES [jh].[Mentors] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MentorChangeRequests_Mentors_RequestedMentorId] FOREIGN KEY ([RequestedMentorId]) REFERENCES [jh].[Mentors] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MentorChangeRequests_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MentorChangeRequests_Tracks_TrackId] FOREIGN KEY ([TrackId]) REFERENCES [jh].[Tracks] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025002819_AddAdminReviewNotes'
)
BEGIN
    CREATE TABLE [jh].[ProjectUseCases] (
        [Id] uniqueidentifier NOT NULL,
        [SquadId] uniqueidentifier NOT NULL,
        [Title] nvarchar(150) NOT NULL,
        [Actor] nvarchar(80) NOT NULL,
        [Description] nvarchar(2000) NOT NULL,
        [Preconditions] nvarchar(1000) NOT NULL,
        [MainFlow] nvarchar(4000) NOT NULL,
        [AcceptanceCriteria] nvarchar(2000) NOT NULL,
        [Role] nvarchar(30) NULL,
        [SortOrder] int NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [UpdatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_ProjectUseCases] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProjectUseCases_Squads_SquadId] FOREIGN KEY ([SquadId]) REFERENCES [jh].[Squads] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025002819_AddAdminReviewNotes'
)
BEGIN
    CREATE INDEX [IX_Announcements_Audience_CreatedUtc] ON [jh].[Announcements] ([Audience], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025002819_AddAdminReviewNotes'
)
BEGIN
    CREATE INDEX [IX_Announcements_TrackId] ON [jh].[Announcements] ([TrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025002819_AddAdminReviewNotes'
)
BEGIN
    CREATE INDEX [IX_MentorChangeRequests_CurrentMentorId] ON [jh].[MentorChangeRequests] ([CurrentMentorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025002819_AddAdminReviewNotes'
)
BEGIN
    CREATE INDEX [IX_MentorChangeRequests_RequestedMentorId] ON [jh].[MentorChangeRequests] ([RequestedMentorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025002819_AddAdminReviewNotes'
)
BEGIN
    CREATE INDEX [IX_MentorChangeRequests_Status_CreatedUtc] ON [jh].[MentorChangeRequests] ([Status], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025002819_AddAdminReviewNotes'
)
BEGIN
    CREATE INDEX [IX_MentorChangeRequests_StudentId_Status] ON [jh].[MentorChangeRequests] ([StudentId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025002819_AddAdminReviewNotes'
)
BEGIN
    CREATE INDEX [IX_MentorChangeRequests_TrackId] ON [jh].[MentorChangeRequests] ([TrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025002819_AddAdminReviewNotes'
)
BEGIN
    CREATE INDEX [IX_ProjectUseCases_SquadId_SortOrder] ON [jh].[ProjectUseCases] ([SquadId], [SortOrder]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025002819_AddAdminReviewNotes'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261025002819_AddAdminReviewNotes', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025003355_AddMentorTrackRequests'
)
BEGIN

    IF OBJECT_ID(N'[jh].[MentorTrackRequests]', N'U') IS NOT NULL AND COL_LENGTH(N'jh.MentorTrackRequests', N'Note') IS NULL
    BEGIN
        EXEC sp_rename N'jh.MentorTrackRequests', N'MentorTrackRequests_Archive';
        IF OBJECT_ID(N'[jh].[PK_MentorTrackRequests]', N'PK') IS NOT NULL EXEC sp_rename N'jh.PK_MentorTrackRequests', N'PK_MentorTrackRequests_Archive', N'OBJECT';
    END
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025003355_AddMentorTrackRequests'
)
BEGIN
    CREATE TABLE [jh].[MentorTrackRequests] (
        [Id] uniqueidentifier NOT NULL,
        [MentorId] uniqueidentifier NOT NULL,
        [TrackId] uniqueidentifier NOT NULL,
        [Note] nvarchar(500) NULL,
        [Status] nvarchar(30) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [DecidedUtc] datetime2 NULL,
        [Reason] nvarchar(500) NULL,
        CONSTRAINT [PK_MentorTrackRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MentorTrackRequests_Mentors_MentorId] FOREIGN KEY ([MentorId]) REFERENCES [jh].[Mentors] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MentorTrackRequests_Tracks_TrackId] FOREIGN KEY ([TrackId]) REFERENCES [jh].[Tracks] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025003355_AddMentorTrackRequests'
)
BEGIN
    CREATE TABLE [jh].[MentorTracks] (
        [Id] uniqueidentifier NOT NULL,
        [MentorId] uniqueidentifier NOT NULL,
        [TrackId] uniqueidentifier NOT NULL,
        [AddedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_MentorTracks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MentorTracks_Mentors_MentorId] FOREIGN KEY ([MentorId]) REFERENCES [jh].[Mentors] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MentorTracks_Tracks_TrackId] FOREIGN KEY ([TrackId]) REFERENCES [jh].[Tracks] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025003355_AddMentorTrackRequests'
)
BEGIN
    CREATE INDEX [IX_MentorTrackRequests_MentorId_Status] ON [jh].[MentorTrackRequests] ([MentorId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025003355_AddMentorTrackRequests'
)
BEGIN
    CREATE INDEX [IX_MentorTrackRequests_Status_CreatedUtc] ON [jh].[MentorTrackRequests] ([Status], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025003355_AddMentorTrackRequests'
)
BEGIN
    CREATE INDEX [IX_MentorTrackRequests_TrackId] ON [jh].[MentorTrackRequests] ([TrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025003355_AddMentorTrackRequests'
)
BEGIN
    CREATE UNIQUE INDEX [IX_MentorTracks_MentorId_TrackId] ON [jh].[MentorTracks] ([MentorId], [TrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025003355_AddMentorTrackRequests'
)
BEGIN
    CREATE INDEX [IX_MentorTracks_TrackId] ON [jh].[MentorTracks] ([TrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025003355_AddMentorTrackRequests'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261025003355_AddMentorTrackRequests', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025151950_AddVideoLinksAndGrammarCoach'
)
BEGIN
    CREATE TABLE [jh].[GrammarExercises] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [TopicKey] nvarchar(30) NOT NULL,
        [Kind] nvarchar(20) NOT NULL,
        [PayloadJson] nvarchar(max) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [AnsweredUtc] datetime2 NULL,
        [Score] int NULL,
        [Total] int NULL,
        CONSTRAINT [PK_GrammarExercises] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_GrammarExercises_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025151950_AddVideoLinksAndGrammarCoach'
)
BEGIN
    CREATE TABLE [jh].[GrammarPassages] (
        [Id] uniqueidentifier NOT NULL,
        [OwnerId] uniqueidentifier NOT NULL,
        [ByTeacher] bit NOT NULL,
        [SchoolId] uniqueidentifier NULL,
        [Grade] int NULL,
        [Title] nvarchar(150) NOT NULL,
        [SourceText] nvarchar(3000) NOT NULL,
        [SentencesJson] nvarchar(max) NOT NULL,
        [IsPublished] bit NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [UpdatedUtc] datetime2 NOT NULL,
        [PublishedUtc] datetime2 NULL,
        CONSTRAINT [PK_GrammarPassages] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025151950_AddVideoLinksAndGrammarCoach'
)
BEGIN
    CREATE TABLE [jh].[GrammarProgress] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [TopicKey] nvarchar(30) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [Difficulty] int NOT NULL,
        [RightSentences] int NOT NULL,
        [WrongSentences] int NOT NULL,
        [QuickCheckScore] int NULL,
        [UpdatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_GrammarProgress] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_GrammarProgress_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025151950_AddVideoLinksAndGrammarCoach'
)
BEGIN
    CREATE TABLE [jh].[VideoSubjectLinks] (
        [Id] uniqueidentifier NOT NULL,
        [TeacherId] uniqueidentifier NOT NULL,
        [SchoolId] uniqueidentifier NOT NULL,
        [Grade] int NOT NULL,
        [TrackVideoId] uniqueidentifier NOT NULL,
        [Subject] nvarchar(30) NOT NULL,
        [SummaryJson] nvarchar(2000) NOT NULL,
        [LinkTitle] nvarchar(200) NOT NULL,
        [LinkText] nvarchar(1000) NOT NULL,
        [QuestionsJson] nvarchar(max) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [UpdatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_VideoSubjectLinks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_VideoSubjectLinks_Teachers_TeacherId] FOREIGN KEY ([TeacherId]) REFERENCES [jh].[Teachers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_VideoSubjectLinks_TrackVideos_TrackVideoId] FOREIGN KEY ([TrackVideoId]) REFERENCES [jh].[TrackVideos] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025151950_AddVideoLinksAndGrammarCoach'
)
BEGIN
    CREATE TABLE [jh].[VideoLinkChecks] (
        [Id] uniqueidentifier NOT NULL,
        [LinkId] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [Correct] int NOT NULL,
        [Total] int NOT NULL,
        [AnswersJson] nvarchar(200) NOT NULL,
        [AnsweredUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_VideoLinkChecks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_VideoLinkChecks_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_VideoLinkChecks_VideoSubjectLinks_LinkId] FOREIGN KEY ([LinkId]) REFERENCES [jh].[VideoSubjectLinks] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025151950_AddVideoLinksAndGrammarCoach'
)
BEGIN
    CREATE INDEX [IX_GrammarExercises_StudentId_CreatedUtc] ON [jh].[GrammarExercises] ([StudentId], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025151950_AddVideoLinksAndGrammarCoach'
)
BEGIN
    CREATE INDEX [IX_GrammarPassages_OwnerId] ON [jh].[GrammarPassages] ([OwnerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025151950_AddVideoLinksAndGrammarCoach'
)
BEGIN
    CREATE INDEX [IX_GrammarPassages_SchoolId_Grade_IsPublished] ON [jh].[GrammarPassages] ([SchoolId], [Grade], [IsPublished]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025151950_AddVideoLinksAndGrammarCoach'
)
BEGIN
    CREATE UNIQUE INDEX [IX_GrammarProgress_StudentId_TopicKey] ON [jh].[GrammarProgress] ([StudentId], [TopicKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025151950_AddVideoLinksAndGrammarCoach'
)
BEGIN
    CREATE UNIQUE INDEX [IX_VideoLinkChecks_LinkId_StudentId] ON [jh].[VideoLinkChecks] ([LinkId], [StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025151950_AddVideoLinksAndGrammarCoach'
)
BEGIN
    CREATE INDEX [IX_VideoLinkChecks_StudentId] ON [jh].[VideoLinkChecks] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025151950_AddVideoLinksAndGrammarCoach'
)
BEGIN
    CREATE INDEX [IX_VideoSubjectLinks_SchoolId_Grade_CreatedUtc] ON [jh].[VideoSubjectLinks] ([SchoolId], [Grade], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025151950_AddVideoLinksAndGrammarCoach'
)
BEGIN
    CREATE INDEX [IX_VideoSubjectLinks_TeacherId] ON [jh].[VideoSubjectLinks] ([TeacherId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025151950_AddVideoLinksAndGrammarCoach'
)
BEGIN
    CREATE INDEX [IX_VideoSubjectLinks_TrackVideoId] ON [jh].[VideoSubjectLinks] ([TrackVideoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025151950_AddVideoLinksAndGrammarCoach'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261025151950_AddVideoLinksAndGrammarCoach', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    ALTER TABLE [jh].[SquadWorkLinks] ADD [CheckStatus] nvarchar(30) NOT NULL DEFAULT N'Unknown';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    ALTER TABLE [jh].[SquadWorkLinks] ADD [CheckedUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    ALTER TABLE [jh].[Squads] ADD [Goals] nvarchar(2000) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    ALTER TABLE [jh].[Squads] ADD [TechStack] nvarchar(300) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    ALTER TABLE [jh].[SquadReviews] ADD [AverageScore] decimal(3,1) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    ALTER TABLE [jh].[SquadReviews] ADD [Round] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN

    WITH numbered AS (SELECT [Round], ROW_NUMBER() OVER (PARTITION BY [SquadId] ORDER BY [CreatedUtc]) AS n FROM [jh].[SquadReviews])
    UPDATE numbered SET [Round] = n;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    ALTER TABLE [jh].[SquadReviews] ADD [SubmittedUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE TABLE [jh].[MentorReports] (
        [Id] uniqueidentifier NOT NULL,
        [MentorId] uniqueidentifier NOT NULL,
        [SquadId] uniqueidentifier NULL,
        [StudentId] uniqueidentifier NULL,
        [Category] nvarchar(30) NOT NULL,
        [Message] nvarchar(2000) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [AdminReply] nvarchar(2000) NULL,
        [RepliedById] uniqueidentifier NULL,
        [RepliedUtc] datetime2 NULL,
        CONSTRAINT [PK_MentorReports] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MentorReports_Mentors_MentorId] FOREIGN KEY ([MentorId]) REFERENCES [jh].[Mentors] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MentorReports_Squads_SquadId] FOREIGN KEY ([SquadId]) REFERENCES [jh].[Squads] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MentorReports_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE TABLE [jh].[ProjectDeliverables] (
        [Id] uniqueidentifier NOT NULL,
        [SquadId] uniqueidentifier NOT NULL,
        [Title] nvarchar(150) NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_ProjectDeliverables] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProjectDeliverables_Squads_SquadId] FOREIGN KEY ([SquadId]) REFERENCES [jh].[Squads] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE TABLE [jh].[SprintDateChangeRequests] (
        [Id] uniqueidentifier NOT NULL,
        [SquadId] uniqueidentifier NOT NULL,
        [SprintId] uniqueidentifier NOT NULL,
        [MentorId] uniqueidentifier NOT NULL,
        [CurrentEndDate] date NOT NULL,
        [ProposedEndDate] date NOT NULL,
        [Reason] nvarchar(500) NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [DecidedUtc] datetime2 NULL,
        [DecisionNote] nvarchar(500) NULL,
        CONSTRAINT [PK_SprintDateChangeRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SprintDateChangeRequests_Mentors_MentorId] FOREIGN KEY ([MentorId]) REFERENCES [jh].[Mentors] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SprintDateChangeRequests_Sprints_SprintId] FOREIGN KEY ([SprintId]) REFERENCES [jh].[Sprints] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SprintDateChangeRequests_Squads_SquadId] FOREIGN KEY ([SquadId]) REFERENCES [jh].[Squads] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE TABLE [jh].[SquadDelays] (
        [Id] uniqueidentifier NOT NULL,
        [SquadId] uniqueidentifier NOT NULL,
        [SprintId] uniqueidentifier NULL,
        [MentorId] uniqueidentifier NOT NULL,
        [Reason] nvarchar(30) NOT NULL,
        [Note] nvarchar(500) NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_SquadDelays] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SquadDelays_Mentors_MentorId] FOREIGN KEY ([MentorId]) REFERENCES [jh].[Mentors] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SquadDelays_Sprints_SprintId] FOREIGN KEY ([SprintId]) REFERENCES [jh].[Sprints] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SquadDelays_Squads_SquadId] FOREIGN KEY ([SquadId]) REFERENCES [jh].[Squads] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE TABLE [jh].[SquadReviewDrafts] (
        [Id] uniqueidentifier NOT NULL,
        [SquadId] uniqueidentifier NOT NULL,
        [MentorId] uniqueidentifier NOT NULL,
        [Decision] nvarchar(30) NULL,
        [Feedback] nvarchar(2000) NULL,
        [UpdatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_SquadReviewDrafts] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SquadReviewDrafts_Mentors_MentorId] FOREIGN KEY ([MentorId]) REFERENCES [jh].[Mentors] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SquadReviewDrafts_Squads_SquadId] FOREIGN KEY ([SquadId]) REFERENCES [jh].[Squads] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE TABLE [jh].[StudentReviews] (
        [Id] uniqueidentifier NOT NULL,
        [SquadId] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [MentorId] uniqueidentifier NOT NULL,
        [Round] int NOT NULL,
        [QualityOfWork] int NULL,
        [DeliveredOnTime] int NULL,
        [Teamwork] int NULL,
        [Communication] int NULL,
        [RoleSkills] int NULL,
        [Strengths] nvarchar(1000) NULL,
        [ToImprove] nvarchar(1000) NULL,
        [ShareWithStudent] bit NOT NULL,
        [IsDone] bit NOT NULL,
        [UpdatedUtc] datetime2 NOT NULL,
        [SubmittedUtc] datetime2 NULL,
        CONSTRAINT [PK_StudentReviews] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_StudentReviews_Mentors_MentorId] FOREIGN KEY ([MentorId]) REFERENCES [jh].[Mentors] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentReviews_Squads_SquadId] FOREIGN KEY ([SquadId]) REFERENCES [jh].[Squads] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentReviews_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE INDEX [IX_MentorReports_MentorId_CreatedUtc] ON [jh].[MentorReports] ([MentorId], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE INDEX [IX_MentorReports_RepliedUtc] ON [jh].[MentorReports] ([RepliedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE INDEX [IX_MentorReports_SquadId] ON [jh].[MentorReports] ([SquadId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE INDEX [IX_MentorReports_StudentId] ON [jh].[MentorReports] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE INDEX [IX_ProjectDeliverables_SquadId_SortOrder] ON [jh].[ProjectDeliverables] ([SquadId], [SortOrder]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE INDEX [IX_SprintDateChangeRequests_MentorId] ON [jh].[SprintDateChangeRequests] ([MentorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE INDEX [IX_SprintDateChangeRequests_SprintId] ON [jh].[SprintDateChangeRequests] ([SprintId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE INDEX [IX_SprintDateChangeRequests_SquadId] ON [jh].[SprintDateChangeRequests] ([SquadId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE INDEX [IX_SprintDateChangeRequests_Status_CreatedUtc] ON [jh].[SprintDateChangeRequests] ([Status], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE INDEX [IX_SquadDelays_MentorId] ON [jh].[SquadDelays] ([MentorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE INDEX [IX_SquadDelays_SprintId] ON [jh].[SquadDelays] ([SprintId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE INDEX [IX_SquadDelays_SquadId_CreatedUtc] ON [jh].[SquadDelays] ([SquadId], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE INDEX [IX_SquadReviewDrafts_MentorId] ON [jh].[SquadReviewDrafts] ([MentorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SquadReviewDrafts_SquadId_MentorId] ON [jh].[SquadReviewDrafts] ([SquadId], [MentorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE INDEX [IX_StudentReviews_MentorId_UpdatedUtc] ON [jh].[StudentReviews] ([MentorId], [UpdatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StudentReviews_SquadId_Round_StudentId] ON [jh].[StudentReviews] ([SquadId], [Round], [StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    CREATE INDEX [IX_StudentReviews_StudentId] ON [jh].[StudentReviews] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025215443_AddMentorArea'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261025215443_AddMentorArea', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025222641_AddMentorAreaPhase2'
)
BEGIN
    ALTER TABLE [jh].[Users] ADD [PasswordChangedUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025222641_AddMentorAreaPhase2'
)
BEGIN
    ALTER TABLE [jh].[Mentors] ADD [MaxSquads] int NOT NULL DEFAULT 5;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025222641_AddMentorAreaPhase2'
)
BEGIN
    ALTER TABLE [jh].[Mentors] ADD [MaxStudents] int NOT NULL DEFAULT 40;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025222641_AddMentorAreaPhase2'
)
BEGIN
    CREATE TABLE [jh].[MentorAnnouncements] (
        [Id] uniqueidentifier NOT NULL,
        [MentorId] uniqueidentifier NOT NULL,
        [Title] nvarchar(120) NOT NULL,
        [Body] nvarchar(1000) NOT NULL,
        [Link] nvarchar(500) NULL,
        [Language] nvarchar(2) NOT NULL,
        [SquadIds] nvarchar(800) NOT NULL,
        [IncludeMentees] bit NOT NULL,
        [SendAtUtc] datetime2 NULL,
        [SentUtc] datetime2 NULL,
        [RecipientCount] int NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [UpdatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_MentorAnnouncements] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MentorAnnouncements_Mentors_MentorId] FOREIGN KEY ([MentorId]) REFERENCES [jh].[Mentors] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025222641_AddMentorAreaPhase2'
)
BEGIN
    CREATE TABLE [jh].[MentorNotificationSettings] (
        [Id] uniqueidentifier NOT NULL,
        [MentorId] uniqueidentifier NOT NULL,
        [NewSquad] bit NOT NULL,
        [Submission] bit NOT NULL,
        [Warning] bit NOT NULL,
        [ChatMessage] bit NOT NULL,
        [AdminReply] bit NOT NULL,
        CONSTRAINT [PK_MentorNotificationSettings] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MentorNotificationSettings_Mentors_MentorId] FOREIGN KEY ([MentorId]) REFERENCES [jh].[Mentors] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025222641_AddMentorAreaPhase2'
)
BEGIN
    CREATE TABLE [jh].[MentorStudentNotes] (
        [Id] uniqueidentifier NOT NULL,
        [MentorId] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [Text] nvarchar(2000) NOT NULL,
        [IsShared] bit NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_MentorStudentNotes] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MentorStudentNotes_Mentors_MentorId] FOREIGN KEY ([MentorId]) REFERENCES [jh].[Mentors] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MentorStudentNotes_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025222641_AddMentorAreaPhase2'
)
BEGIN
    CREATE TABLE [jh].[MentorTimeOffs] (
        [Id] uniqueidentifier NOT NULL,
        [MentorId] uniqueidentifier NOT NULL,
        [StartDate] date NOT NULL,
        [EndDate] date NOT NULL,
        [Reason] nvarchar(120) NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [RemovedUtc] datetime2 NULL,
        CONSTRAINT [PK_MentorTimeOffs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MentorTimeOffs_Mentors_MentorId] FOREIGN KEY ([MentorId]) REFERENCES [jh].[Mentors] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025222641_AddMentorAreaPhase2'
)
BEGIN
    CREATE TABLE [jh].[ReportExports] (
        [Id] uniqueidentifier NOT NULL,
        [MentorId] uniqueidentifier NOT NULL,
        [SquadId] uniqueidentifier NULL,
        [StudentId] uniqueidentifier NULL,
        [Language] nvarchar(2) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_ReportExports] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ReportExports_Mentors_MentorId] FOREIGN KEY ([MentorId]) REFERENCES [jh].[Mentors] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025222641_AddMentorAreaPhase2'
)
BEGIN
    CREATE TABLE [jh].[MentorAnnouncementRecipients] (
        [Id] uniqueidentifier NOT NULL,
        [AnnouncementId] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [NotificationId] uniqueidentifier NULL,
        CONSTRAINT [PK_MentorAnnouncementRecipients] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MentorAnnouncementRecipients_MentorAnnouncements_AnnouncementId] FOREIGN KEY ([AnnouncementId]) REFERENCES [jh].[MentorAnnouncements] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MentorAnnouncementRecipients_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025222641_AddMentorAreaPhase2'
)
BEGIN
    CREATE UNIQUE INDEX [IX_MentorAnnouncementRecipients_AnnouncementId_StudentId] ON [jh].[MentorAnnouncementRecipients] ([AnnouncementId], [StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025222641_AddMentorAreaPhase2'
)
BEGIN
    CREATE INDEX [IX_MentorAnnouncementRecipients_StudentId] ON [jh].[MentorAnnouncementRecipients] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025222641_AddMentorAreaPhase2'
)
BEGIN
    CREATE INDEX [IX_MentorAnnouncements_MentorId_CreatedUtc] ON [jh].[MentorAnnouncements] ([MentorId], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025222641_AddMentorAreaPhase2'
)
BEGIN
    CREATE INDEX [IX_MentorAnnouncements_SentUtc_SendAtUtc] ON [jh].[MentorAnnouncements] ([SentUtc], [SendAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025222641_AddMentorAreaPhase2'
)
BEGIN
    CREATE UNIQUE INDEX [IX_MentorNotificationSettings_MentorId] ON [jh].[MentorNotificationSettings] ([MentorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025222641_AddMentorAreaPhase2'
)
BEGIN
    CREATE INDEX [IX_MentorStudentNotes_MentorId_StudentId_CreatedUtc] ON [jh].[MentorStudentNotes] ([MentorId], [StudentId], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025222641_AddMentorAreaPhase2'
)
BEGIN
    CREATE INDEX [IX_MentorStudentNotes_StudentId] ON [jh].[MentorStudentNotes] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025222641_AddMentorAreaPhase2'
)
BEGIN
    CREATE INDEX [IX_MentorTimeOffs_MentorId_StartDate] ON [jh].[MentorTimeOffs] ([MentorId], [StartDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025222641_AddMentorAreaPhase2'
)
BEGIN
    CREATE INDEX [IX_ReportExports_MentorId_SquadId] ON [jh].[ReportExports] ([MentorId], [SquadId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025222641_AddMentorAreaPhase2'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261025222641_AddMentorAreaPhase2', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025225523_AddTeacherWorkspaceAndGrammarTopics'
)
BEGIN
    CREATE TABLE [jh].[ClassChannelMessages] (
        [Id] uniqueidentifier NOT NULL,
        [ClassId] uniqueidentifier NOT NULL,
        [SenderId] uniqueidentifier NOT NULL,
        [SenderRole] nvarchar(20) NOT NULL,
        [Text] nvarchar(2000) NOT NULL,
        [IsBroadcast] bit NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_ClassChannelMessages] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ClassChannelMessages_SchoolClasses_ClassId] FOREIGN KEY ([ClassId]) REFERENCES [jh].[SchoolClasses] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025225523_AddTeacherWorkspaceAndGrammarTopics'
)
BEGIN
    CREATE TABLE [jh].[GrammarCorrections] (
        [Id] uniqueidentifier NOT NULL,
        [PassageId] uniqueidentifier NOT NULL,
        [TeacherId] uniqueidentifier NOT NULL,
        [Sentence] nvarchar(400) NOT NULL,
        [Word] nvarchar(60) NOT NULL,
        [AiRole] nvarchar(60) NOT NULL,
        [TeacherRole] nvarchar(60) NOT NULL,
        [Note] nvarchar(300) NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_GrammarCorrections] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_GrammarCorrections_GrammarPassages_PassageId] FOREIGN KEY ([PassageId]) REFERENCES [jh].[GrammarPassages] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025225523_AddTeacherWorkspaceAndGrammarTopics'
)
BEGIN
    CREATE TABLE [jh].[GrammarTopics] (
        [Id] uniqueidentifier NOT NULL,
        [Key] nvarchar(30) NOT NULL,
        [TitleAr] nvarchar(80) NOT NULL,
        [TitleEn] nvarchar(80) NOT NULL,
        [DescriptionAr] nvarchar(300) NULL,
        [Roles] nvarchar(400) NOT NULL,
        [VideoUrl] nvarchar(500) NULL,
        [NotesJson] nvarchar(2000) NOT NULL,
        [Order] int NOT NULL,
        [IsActive] bit NOT NULL,
        [UpdatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_GrammarTopics] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025225523_AddTeacherWorkspaceAndGrammarTopics'
)
BEGIN
    CREATE TABLE [jh].[StudentNudges] (
        [Id] uniqueidentifier NOT NULL,
        [TeacherId] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [Kind] nvarchar(20) NOT NULL,
        [AssignmentId] uniqueidentifier NULL,
        [Text] nvarchar(500) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_StudentNudges] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_StudentNudges_Teachers_TeacherId] FOREIGN KEY ([TeacherId]) REFERENCES [jh].[Teachers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025225523_AddTeacherWorkspaceAndGrammarTopics'
)
BEGIN
    CREATE TABLE [jh].[TeacherEvents] (
        [Id] uniqueidentifier NOT NULL,
        [TeacherId] uniqueidentifier NOT NULL,
        [Kind] nvarchar(20) NOT NULL,
        [Title] nvarchar(150) NOT NULL,
        [Notes] nvarchar(1000) NULL,
        [Location] nvarchar(200) NULL,
        [ClassId] uniqueidentifier NULL,
        [StudentId] uniqueidentifier NULL,
        [StartUtc] datetime2 NOT NULL,
        [EndUtc] datetime2 NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_TeacherEvents] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TeacherEvents_Teachers_TeacherId] FOREIGN KEY ([TeacherId]) REFERENCES [jh].[Teachers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025225523_AddTeacherWorkspaceAndGrammarTopics'
)
BEGIN
    CREATE TABLE [jh].[TeacherSettings] (
        [Id] uniqueidentifier NOT NULL,
        [BookingSlug] nvarchar(40) NOT NULL,
        [OfficeLocation] nvarchar(200) NULL,
        [NotifyMessages] bit NOT NULL,
        [NotifySubmissions] bit NOT NULL,
        [NotifyQuestions] bit NOT NULL,
        [WeeklyDigest] bit NOT NULL,
        [UpdatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_TeacherSettings] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TeacherSettings_Teachers_Id] FOREIGN KEY ([Id]) REFERENCES [jh].[Teachers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025225523_AddTeacherWorkspaceAndGrammarTopics'
)
BEGIN
    CREATE INDEX [IX_ClassChannelMessages_ClassId_CreatedUtc] ON [jh].[ClassChannelMessages] ([ClassId], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025225523_AddTeacherWorkspaceAndGrammarTopics'
)
BEGIN
    CREATE INDEX [IX_GrammarCorrections_CreatedUtc] ON [jh].[GrammarCorrections] ([CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025225523_AddTeacherWorkspaceAndGrammarTopics'
)
BEGIN
    CREATE INDEX [IX_GrammarCorrections_PassageId] ON [jh].[GrammarCorrections] ([PassageId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025225523_AddTeacherWorkspaceAndGrammarTopics'
)
BEGIN
    CREATE UNIQUE INDEX [IX_GrammarTopics_Key] ON [jh].[GrammarTopics] ([Key]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025225523_AddTeacherWorkspaceAndGrammarTopics'
)
BEGIN
    CREATE INDEX [IX_StudentNudges_StudentId] ON [jh].[StudentNudges] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025225523_AddTeacherWorkspaceAndGrammarTopics'
)
BEGIN
    CREATE INDEX [IX_StudentNudges_TeacherId_CreatedUtc] ON [jh].[StudentNudges] ([TeacherId], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025225523_AddTeacherWorkspaceAndGrammarTopics'
)
BEGIN
    CREATE INDEX [IX_TeacherEvents_ClassId_StartUtc] ON [jh].[TeacherEvents] ([ClassId], [StartUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025225523_AddTeacherWorkspaceAndGrammarTopics'
)
BEGIN
    CREATE INDEX [IX_TeacherEvents_TeacherId_StartUtc] ON [jh].[TeacherEvents] ([TeacherId], [StartUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025225523_AddTeacherWorkspaceAndGrammarTopics'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TeacherSettings_BookingSlug] ON [jh].[TeacherSettings] ([BookingSlug]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025225523_AddTeacherWorkspaceAndGrammarTopics'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261025225523_AddTeacherWorkspaceAndGrammarTopics', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025225532_AddAnnouncementDraftsAndSchedule'
)
BEGIN
    ALTER TABLE [jh].[Announcements] ADD [IsDraft] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025225532_AddAnnouncementDraftsAndSchedule'
)
BEGIN
    ALTER TABLE [jh].[Announcements] ADD [PublishAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261025225532_AddAnnouncementDraftsAndSchedule'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261025225532_AddAnnouncementDraftsAndSchedule', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    DROP INDEX [IX_RefreshTokens_UserId] ON [jh].[RefreshTokens];
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    ALTER TABLE [jh].[RefreshTokens] ADD [CreatedByIp] nvarchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    ALTER TABLE [jh].[RefreshTokens] ADD [UserAgent] nvarchar(400) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    ALTER TABLE [jh].[Badges] ADD [CreatedUtc] datetime2 NOT NULL DEFAULT '0001-01-01T00:00:00.0000000';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    ALTER TABLE [jh].[Badges] ADD [Description] nvarchar(300) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    ALTER TABLE [jh].[Badges] ADD [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    ALTER TABLE [jh].[Badges] ADD [Rarity] nvarchar(30) NOT NULL DEFAULT N'Common';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    ALTER TABLE [jh].[Badges] ADD [XpBonus] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    CREATE TABLE [jh].[AdminAuditEntries] (
        [Id] uniqueidentifier NOT NULL,
        [ActorId] uniqueidentifier NULL,
        [ActorName] nvarchar(200) NOT NULL,
        [ActorRole] nvarchar(30) NULL,
        [Action] nvarchar(300) NOT NULL,
        [Module] nvarchar(50) NOT NULL,
        [Summary] nvarchar(500) NOT NULL,
        [TargetId] uniqueidentifier NULL,
        [StatusCode] int NOT NULL,
        [Ip] nvarchar(64) NULL,
        [UserAgent] nvarchar(400) NULL,
        [Severity] nvarchar(30) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_AdminAuditEntries] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    CREATE TABLE [jh].[LoginAttempts] (
        [Id] uniqueidentifier NOT NULL,
        [Email] nvarchar(256) NOT NULL,
        [UserId] uniqueidentifier NULL,
        [Role] nvarchar(30) NULL,
        [Succeeded] bit NOT NULL,
        [FailureReason] nvarchar(60) NULL,
        [AdminLogin] bit NOT NULL,
        [Ip] nvarchar(64) NULL,
        [UserAgent] nvarchar(400) NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_LoginAttempts] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    CREATE TABLE [jh].[TrackCertificates] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [TrackId] uniqueidentifier NOT NULL,
        [Kind] nvarchar(30) NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [CredentialId] nvarchar(20) NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [RequestedUtc] datetime2 NOT NULL,
        [IssuedUtc] datetime2 NULL,
        [IssuedById] uniqueidentifier NULL,
        [RevokedUtc] datetime2 NULL,
        [RevokeReason] nvarchar(500) NULL,
        [SquadId] uniqueidentifier NULL,
        [Score] decimal(5,2) NULL,
        [SignerName] nvarchar(150) NULL,
        [SignerTitle] nvarchar(100) NULL,
        CONSTRAINT [PK_TrackCertificates] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TrackCertificates_Squads_SquadId] FOREIGN KEY ([SquadId]) REFERENCES [jh].[Squads] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TrackCertificates_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TrackCertificates_Tracks_TrackId] FOREIGN KEY ([TrackId]) REFERENCES [jh].[Tracks] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    CREATE TABLE [jh].[XpRules] (
        [Id] uniqueidentifier NOT NULL,
        [Reason] nvarchar(30) NOT NULL,
        [Points] int NOT NULL,
        [DailyLimit] int NULL,
        [IsActive] bit NOT NULL,
        [UpdatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_XpRules] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    CREATE INDEX [IX_RefreshTokens_UserId_RevokedUtc_ExpiresUtc] ON [jh].[RefreshTokens] ([UserId], [RevokedUtc], [ExpiresUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    CREATE INDEX [IX_AdminAuditEntries_ActorId_CreatedUtc] ON [jh].[AdminAuditEntries] ([ActorId], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    CREATE INDEX [IX_AdminAuditEntries_CreatedUtc] ON [jh].[AdminAuditEntries] ([CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    CREATE INDEX [IX_AdminAuditEntries_Module_CreatedUtc] ON [jh].[AdminAuditEntries] ([Module], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    CREATE INDEX [IX_AdminAuditEntries_Severity_CreatedUtc] ON [jh].[AdminAuditEntries] ([Severity], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    CREATE INDEX [IX_LoginAttempts_CreatedUtc] ON [jh].[LoginAttempts] ([CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    CREATE INDEX [IX_LoginAttempts_Succeeded_CreatedUtc] ON [jh].[LoginAttempts] ([Succeeded], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    CREATE INDEX [IX_LoginAttempts_UserId_CreatedUtc] ON [jh].[LoginAttempts] ([UserId], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TrackCertificates_CredentialId] ON [jh].[TrackCertificates] ([CredentialId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    CREATE INDEX [IX_TrackCertificates_SquadId] ON [jh].[TrackCertificates] ([SquadId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    CREATE INDEX [IX_TrackCertificates_Status] ON [jh].[TrackCertificates] ([Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    CREATE INDEX [IX_TrackCertificates_StudentId_TrackId_Kind] ON [jh].[TrackCertificates] ([StudentId], [TrackId], [Kind]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    CREATE INDEX [IX_TrackCertificates_TrackId] ON [jh].[TrackCertificates] ([TrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    CREATE UNIQUE INDEX [IX_XpRules_Reason] ON [jh].[XpRules] ([Reason]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026003834_AddAdminSecurityCertificatesRewards'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261026003834_AddAdminSecurityCertificatesRewards', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026122450_AddCurriculumLessonVideo'
)
BEGIN
    ALTER TABLE [jh].[CurriculumLessons] ADD [VideoUrl] nvarchar(500) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026122450_AddCurriculumLessonVideo'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261026122450_AddCurriculumLessonVideo', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026125352_RemoveShortVideos'
)
BEGIN
    IF COL_LENGTH(N'jh.GrammarTopics', N'ShortVideoUrl') IS NOT NULL ALTER TABLE [jh].[GrammarTopics] DROP COLUMN [ShortVideoUrl];
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026125352_RemoveShortVideos'
)
BEGIN
    IF COL_LENGTH(N'jh.CurriculumLessons', N'ShortVideoUrl') IS NOT NULL ALTER TABLE [jh].[CurriculumLessons] DROP COLUMN [ShortVideoUrl];
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026125352_RemoveShortVideos'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261026125352_RemoveShortVideos', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026132850_AddCourseLevelCertificates'
)
BEGIN
    ALTER TABLE [jh].[TrackCertificates] ADD [Level] nvarchar(30) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026132850_AddCourseLevelCertificates'
)
BEGIN
    ALTER TABLE [jh].[TrackCertificates] ADD [ModuleId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026132850_AddCourseLevelCertificates'
)
BEGIN
    CREATE INDEX [IX_TrackCertificates_ModuleId] ON [jh].[TrackCertificates] ([ModuleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026132850_AddCourseLevelCertificates'
)
BEGIN
    ALTER TABLE [jh].[TrackCertificates] ADD CONSTRAINT [FK_TrackCertificates_Modules_ModuleId] FOREIGN KEY ([ModuleId]) REFERENCES [jh].[Modules] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026132850_AddCourseLevelCertificates'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261026132850_AddCourseLevelCertificates', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026140936_AddTrackChangeRequests'
)
BEGIN
    CREATE TABLE [jh].[TrackChangeRequests] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [CurrentTrackId] uniqueidentifier NULL,
        [RequestedTrackId] uniqueidentifier NOT NULL,
        [Level] nvarchar(30) NULL,
        [Status] nvarchar(30) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [DecidedUtc] datetime2 NULL,
        [Reason] nvarchar(500) NULL,
        CONSTRAINT [PK_TrackChangeRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TrackChangeRequests_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [jh].[Students] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TrackChangeRequests_Tracks_CurrentTrackId] FOREIGN KEY ([CurrentTrackId]) REFERENCES [jh].[Tracks] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TrackChangeRequests_Tracks_RequestedTrackId] FOREIGN KEY ([RequestedTrackId]) REFERENCES [jh].[Tracks] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026140936_AddTrackChangeRequests'
)
BEGIN
    CREATE INDEX [IX_TrackChangeRequests_CurrentTrackId] ON [jh].[TrackChangeRequests] ([CurrentTrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026140936_AddTrackChangeRequests'
)
BEGIN
    CREATE INDEX [IX_TrackChangeRequests_RequestedTrackId] ON [jh].[TrackChangeRequests] ([RequestedTrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026140936_AddTrackChangeRequests'
)
BEGIN
    CREATE INDEX [IX_TrackChangeRequests_Status_CreatedUtc] ON [jh].[TrackChangeRequests] ([Status], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026140936_AddTrackChangeRequests'
)
BEGIN
    CREATE INDEX [IX_TrackChangeRequests_StudentId_Status] ON [jh].[TrackChangeRequests] ([StudentId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026140936_AddTrackChangeRequests'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261026140936_AddTrackChangeRequests', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026142058_AddReportSchedules'
)
BEGIN
    CREATE TABLE [jh].[ReportSchedules] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [Enabled] bit NOT NULL,
        [Frequency] nvarchar(30) NOT NULL,
        [DayOfWeek] int NOT NULL,
        [DayOfMonth] int NOT NULL,
        [Language] nvarchar(2) NOT NULL,
        [LastSentUtc] datetime2 NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [UpdatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_ReportSchedules] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ReportSchedules_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [jh].[Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026142058_AddReportSchedules'
)
BEGIN
    CREATE INDEX [IX_ReportSchedules_Enabled] ON [jh].[ReportSchedules] ([Enabled]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026142058_AddReportSchedules'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ReportSchedules_UserId] ON [jh].[ReportSchedules] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026142058_AddReportSchedules'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261026142058_AddReportSchedules', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026150759_AddRolePermissionActions'
)
BEGIN
    ALTER TABLE [jh].[RolePermissions] ADD [CanApprove] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026150759_AddRolePermissionActions'
)
BEGIN
    ALTER TABLE [jh].[RolePermissions] ADD [CanCreate] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026150759_AddRolePermissionActions'
)
BEGIN
    ALTER TABLE [jh].[RolePermissions] ADD [CanExport] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026150759_AddRolePermissionActions'
)
BEGIN
    EXEC(N'UPDATE [jh].[RolePermissions] SET [CanCreate] = [CanEdit];');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026150759_AddRolePermissionActions'
)
BEGIN
    EXEC(N'UPDATE p SET [CanView] = 1, [CanCreate] = 1, [CanEdit] = 1, [CanDelete] = 1, [CanApprove] = 1, [CanExport] = 1 FROM [jh].[RolePermissions] p JOIN [jh].[Roles] r ON r.[Id] = p.[RoleId] WHERE r.[IsSystemRole] = 1 AND r.[Name] = N''System Admin'';');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026150759_AddRolePermissionActions'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261026150759_AddRolePermissionActions', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026221311_AddProjectCatalog'
)
BEGIN
    ALTER TABLE [jh].[Squads] ADD [ProjectId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026221311_AddProjectCatalog'
)
BEGIN
    CREATE TABLE [jh].[Projects] (
        [Id] uniqueidentifier NOT NULL,
        [Title] nvarchar(120) NOT NULL,
        [Description] nvarchar(1000) NOT NULL,
        [LogoUrl] nvarchar(max) NULL,
        [Level] nvarchar(30) NOT NULL,
        [Seats] nvarchar(200) NOT NULL,
        [DurationWeeks] int NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Projects] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026221311_AddProjectCatalog'
)
BEGIN
    CREATE TABLE [jh].[ProjectLinks] (
        [Id] uniqueidentifier NOT NULL,
        [ProjectId] uniqueidentifier NOT NULL,
        [Kind] nvarchar(30) NOT NULL,
        [Label] nvarchar(60) NOT NULL,
        [Url] nvarchar(500) NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_ProjectLinks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProjectLinks_Projects_ProjectId] FOREIGN KEY ([ProjectId]) REFERENCES [jh].[Projects] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026221311_AddProjectCatalog'
)
BEGIN
    CREATE INDEX [IX_Squads_ProjectId] ON [jh].[Squads] ([ProjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026221311_AddProjectCatalog'
)
BEGIN
    CREATE INDEX [IX_ProjectLinks_ProjectId_SortOrder] ON [jh].[ProjectLinks] ([ProjectId], [SortOrder]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026221311_AddProjectCatalog'
)
BEGIN
    CREATE INDEX [IX_Projects_Level] ON [jh].[Projects] ([Level]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026221311_AddProjectCatalog'
)
BEGIN
    ALTER TABLE [jh].[Squads] ADD CONSTRAINT [FK_Squads_Projects_ProjectId] FOREIGN KEY ([ProjectId]) REFERENCES [jh].[Projects] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026221311_AddProjectCatalog'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261026221311_AddProjectCatalog', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026230147_AddProjectBrief'
)
BEGIN
    ALTER TABLE [jh].[Projects] ADD [AcceptanceCriteria] nvarchar(2000) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026230147_AddProjectBrief'
)
BEGIN
    ALTER TABLE [jh].[Projects] ADD [Deliverables] nvarchar(2000) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026230147_AddProjectBrief'
)
BEGIN
    ALTER TABLE [jh].[Projects] ADD [Goals] nvarchar(2000) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026230147_AddProjectBrief'
)
BEGIN
    ALTER TABLE [jh].[Projects] ADD [Problem] nvarchar(2000) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026230147_AddProjectBrief'
)
BEGIN
    ALTER TABLE [jh].[Projects] ADD [RequiredLinks] nvarchar(500) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026230147_AddProjectBrief'
)
BEGIN
    ALTER TABLE [jh].[Projects] ADD [Requirements] nvarchar(4000) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026230147_AddProjectBrief'
)
BEGIN
    ALTER TABLE [jh].[Projects] ADD [TargetUsers] nvarchar(2000) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026230147_AddProjectBrief'
)
BEGIN
    ALTER TABLE [jh].[Projects] ADD [UseCases] nvarchar(4000) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026230147_AddProjectBrief'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261026230147_AddProjectBrief', N'9.0.10');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026231236_AddUnifiedChat'
)
BEGIN
    CREATE TABLE [jh].[Conversations] (
        [Id] uniqueidentifier NOT NULL,
        [Kind] nvarchar(30) NOT NULL,
        [Title] nvarchar(120) NULL,
        [DirectKey] nvarchar(80) NULL,
        [SquadId] uniqueidentifier NULL,
        [ClassId] uniqueidentifier NULL,
        [Audience] nvarchar(30) NULL,
        [SupportUserId] uniqueidentifier NULL,
        [CreatedById] uniqueidentifier NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [LastMessageUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Conversations] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026231236_AddUnifiedChat'
)
BEGIN
    CREATE TABLE [jh].[ChatMessages] (
        [Id] uniqueidentifier NOT NULL,
        [ConversationId] uniqueidentifier NOT NULL,
        [SenderId] uniqueidentifier NOT NULL,
        [Kind] nvarchar(30) NOT NULL,
        [Text] nvarchar(4000) NULL,
        [StickerCode] nvarchar(60) NULL,
        [ReplyToId] uniqueidentifier NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [DeletedUtc] datetime2 NULL,
        CONSTRAINT [PK_ChatMessages] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ChatMessages_Conversations_ConversationId] FOREIGN KEY ([ConversationId]) REFERENCES [jh].[Conversations] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026231236_AddUnifiedChat'
)
BEGIN
    CREATE TABLE [jh].[ConversationMembers] (
        [Id] uniqueidentifier NOT NULL,
        [ConversationId] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [JoinedUtc] datetime2 NOT NULL,
        [LastReadUtc] datetime2 NULL,
        [LeftUtc] datetime2 NULL,
        CONSTRAINT [PK_ConversationMembers] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ConversationMembers_Conversations_ConversationId] FOREIGN KEY ([ConversationId]) REFERENCES [jh].[Conversations] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026231236_AddUnifiedChat'
)
BEGIN
    CREATE TABLE [jh].[ChatAttachments] (
        [Id] uniqueidentifier NOT NULL,
        [MessageId] uniqueidentifier NOT NULL,
        [FileName] nvarchar(200) NOT NULL,
        [ContentType] nvarchar(120) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [StoragePath] nvarchar(300) NOT NULL,
        [IsImage] bit NOT NULL,
        CONSTRAINT [PK_ChatAttachments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ChatAttachments_ChatMessages_MessageId] FOREIGN KEY ([MessageId]) REFERENCES [jh].[ChatMessages] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026231236_AddUnifiedChat'
)
BEGIN
    CREATE TABLE [jh].[ChatReports] (
        [Id] uniqueidentifier NOT NULL,
        [MessageId] uniqueidentifier NOT NULL,
        [ConversationId] uniqueidentifier NOT NULL,
        [ReporterId] uniqueidentifier NOT NULL,
        [Reason] nvarchar(500) NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [ResolvedUtc] datetime2 NULL,
        [ResolvedById] uniqueidentifier NULL,
        CONSTRAINT [PK_ChatReports] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ChatReports_ChatMessages_MessageId] FOREIGN KEY ([MessageId]) REFERENCES [jh].[ChatMessages] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026231236_AddUnifiedChat'
)
BEGIN
    CREATE INDEX [IX_ChatAttachments_MessageId] ON [jh].[ChatAttachments] ([MessageId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026231236_AddUnifiedChat'
)
BEGIN
    CREATE INDEX [IX_ChatMessages_ConversationId_CreatedUtc] ON [jh].[ChatMessages] ([ConversationId], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026231236_AddUnifiedChat'
)
BEGIN
    CREATE INDEX [IX_ChatMessages_SenderId_CreatedUtc] ON [jh].[ChatMessages] ([SenderId], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026231236_AddUnifiedChat'
)
BEGIN
    CREATE INDEX [IX_ChatReports_MessageId] ON [jh].[ChatReports] ([MessageId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026231236_AddUnifiedChat'
)
BEGIN
    CREATE INDEX [IX_ChatReports_ResolvedUtc_CreatedUtc] ON [jh].[ChatReports] ([ResolvedUtc], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026231236_AddUnifiedChat'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ConversationMembers_ConversationId_UserId] ON [jh].[ConversationMembers] ([ConversationId], [UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026231236_AddUnifiedChat'
)
BEGIN
    CREATE INDEX [IX_ConversationMembers_UserId_LeftUtc] ON [jh].[ConversationMembers] ([UserId], [LeftUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026231236_AddUnifiedChat'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Conversations_Audience] ON [jh].[Conversations] ([Audience]) WHERE [Audience] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026231236_AddUnifiedChat'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Conversations_ClassId] ON [jh].[Conversations] ([ClassId]) WHERE [ClassId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026231236_AddUnifiedChat'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Conversations_DirectKey] ON [jh].[Conversations] ([DirectKey]) WHERE [DirectKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026231236_AddUnifiedChat'
)
BEGIN
    CREATE INDEX [IX_Conversations_Kind_LastMessageUtc] ON [jh].[Conversations] ([Kind], [LastMessageUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026231236_AddUnifiedChat'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Conversations_SquadId] ON [jh].[Conversations] ([SquadId]) WHERE [SquadId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026231236_AddUnifiedChat'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Conversations_SupportUserId] ON [jh].[Conversations] ([SupportUserId]) WHERE [SupportUserId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [jh].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261026231236_AddUnifiedChat'
)
BEGIN
    INSERT INTO [jh].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261026231236_AddUnifiedChat', N'9.0.10');
END;

COMMIT;
GO

