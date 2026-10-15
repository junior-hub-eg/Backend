using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "jh");

            migrationBuilder.CreateTable(
                name: "Badges",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Type = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    IconKey = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Badges", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SchoolLessons",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Subject = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Grade = table.Column<int>(type: "int", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SchoolLessons", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Schools",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    City = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Country = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Schools", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Tracks",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ShortDescription = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DiscoveryProfile = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    IconKey = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    HasLessons = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tracks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    FailedLoginCount = table.Column<int>(type: "int", nullable: false),
                    LockoutEndUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastLoginUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Squads",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SchoolId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ProjectTitle = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    ProjectDescription = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Squads", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Squads_Schools_SchoolId",
                        column: x => x.SchoolId,
                        principalSchema: "jh",
                        principalTable: "Schools",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "JobPostings",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Role = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    TrackId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Level = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Skills = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: false),
                    IsSimulation = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobPostings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JobPostings_Tracks_TrackId",
                        column: x => x.TrackId,
                        principalSchema: "jh",
                        principalTable: "Tracks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Mentors",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    TrackId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PhotoUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    YearsOfExperience = table.Column<int>(type: "int", nullable: false),
                    Rating = table.Column<decimal>(type: "decimal(2,1)", precision: 2, scale: 1, nullable: false),
                    Languages = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Availability = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Bio = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Skills = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Mentors", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Mentors_Tracks_TrackId",
                        column: x => x.TrackId,
                        principalSchema: "jh",
                        principalTable: "Tracks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Modules",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrackId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Modules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Modules_Tracks_TrackId",
                        column: x => x.TrackId,
                        principalSchema: "jh",
                        principalTable: "Tracks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TrackQuizQuestions",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrackId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Prompt = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Options = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CorrectOptionIndex = table.Column<int>(type: "int", nullable: false),
                    Explanation = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrackQuizQuestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrackQuizQuestions_Tracks_TrackId",
                        column: x => x.TrackId,
                        principalSchema: "jh",
                        principalTable: "Tracks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TrackVideos",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrackId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    FileUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    PosterUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DurationSeconds = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrackVideos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrackVideos_Tracks_TrackId",
                        column: x => x.TrackId,
                        principalSchema: "jh",
                        principalTable: "Tracks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Students",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SchoolId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Grade = table.Column<int>(type: "int", nullable: false),
                    ClassName = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    PhotoUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    StudentRef = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActiveTrackId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TotalXp = table.Column<int>(type: "int", nullable: false),
                    StreakDays = table.Column<int>(type: "int", nullable: false),
                    LastActiveDate = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Students", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Students_Schools_SchoolId",
                        column: x => x.SchoolId,
                        principalSchema: "jh",
                        principalTable: "Schools",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Students_Tracks_ActiveTrackId",
                        column: x => x.ActiveTrackId,
                        principalSchema: "jh",
                        principalTable: "Tracks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Students_Users_Id",
                        column: x => x.Id,
                        principalSchema: "jh",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Sprints",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SquadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sprints", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Sprints_Squads_SquadId",
                        column: x => x.SquadId,
                        principalSchema: "jh",
                        principalTable: "Squads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecruitmentQuestions",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobPostingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Prompt = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: false),
                    Options = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CorrectOptionIndex = table.Column<int>(type: "int", nullable: false),
                    Feedback = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecruitmentQuestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecruitmentQuestions_JobPostings_JobPostingId",
                        column: x => x.JobPostingId,
                        principalSchema: "jh",
                        principalTable: "JobPostings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Lessons",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Concept = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    VideoUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    DurationSeconds = table.Column<int>(type: "int", nullable: false),
                    TryItStarterCode = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    TryItExpectedOutput = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    XpReward = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Lessons", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Lessons_Modules_ModuleId",
                        column: x => x.ModuleId,
                        principalSchema: "jh",
                        principalTable: "Modules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ActivityEvents",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SchoolId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Text = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    RelatedId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ActivityEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ActivityEvents_Schools_SchoolId",
                        column: x => x.SchoolId,
                        principalSchema: "jh",
                        principalTable: "Schools",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ActivityEvents_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DiscoveryInterviews",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Mode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    MaxQuestions = table.Column<int>(type: "int", nullable: false),
                    ResultSource = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    AiSummary = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: true),
                    PromptVersion = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    ModelId = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    StartedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscoveryInterviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiscoveryInterviews_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "JobApplications",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobPostingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    AppliedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobApplications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JobApplications_JobPostings_JobPostingId",
                        column: x => x.JobPostingId,
                        principalSchema: "jh",
                        principalTable: "JobPostings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobApplications_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MentorAssignments",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MentorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndedUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MentorAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MentorAssignments_Mentors_MentorId",
                        column: x => x.MentorId,
                        principalSchema: "jh",
                        principalTable: "Mentors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MentorAssignments_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Parents",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Relation = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Parents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Parents_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SquadMembers",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SquadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    JoinedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SquadMembers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SquadMembers_Squads_SquadId",
                        column: x => x.SquadId,
                        principalSchema: "jh",
                        principalTable: "Squads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SquadMembers_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StudentBadges",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BadgeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EarnedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentBadges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentBadges_Badges_BadgeId",
                        column: x => x.BadgeId,
                        principalSchema: "jh",
                        principalTable: "Badges",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentBadges_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StudentTracks",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrackId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SelectedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndedUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentTracks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentTracks_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentTracks_Tracks_TrackId",
                        column: x => x.TrackId,
                        principalSchema: "jh",
                        principalTable: "Tracks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TrackQuizAttempts",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrackId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Score = table.Column<int>(type: "int", nullable: false),
                    Total = table.Column<int>(type: "int", nullable: false),
                    Passed = table.Column<bool>(type: "bit", nullable: false),
                    AnswersJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SubmittedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrackQuizAttempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrackQuizAttempts_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TrackQuizAttempts_Tracks_TrackId",
                        column: x => x.TrackId,
                        principalSchema: "jh",
                        principalTable: "Tracks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TrackVideoViews",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrackVideoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WatchedPercent = table.Column<int>(type: "int", nullable: false),
                    CompletedUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrackVideoViews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrackVideoViews_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TrackVideoViews_TrackVideos_TrackVideoId",
                        column: x => x.TrackVideoId,
                        principalSchema: "jh",
                        principalTable: "TrackVideos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "XpTransactions",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Points = table.Column<int>(type: "int", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_XpTransactions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_XpTransactions_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SquadTasks",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SprintId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssigneeStudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    StoryPoints = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SquadTasks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SquadTasks_Sprints_SprintId",
                        column: x => x.SprintId,
                        principalSchema: "jh",
                        principalTable: "Sprints",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SquadTasks_Students_AssigneeStudentId",
                        column: x => x.AssigneeStudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LessonLinks",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SchoolLessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CardHeadline = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    SchoolExample = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    BridgeText = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    GraphSpec = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    BadgeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LessonLinks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LessonLinks_Badges_BadgeId",
                        column: x => x.BadgeId,
                        principalSchema: "jh",
                        principalTable: "Badges",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LessonLinks_Lessons_LessonId",
                        column: x => x.LessonId,
                        principalSchema: "jh",
                        principalTable: "Lessons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LessonLinks_SchoolLessons_SchoolLessonId",
                        column: x => x.SchoolLessonId,
                        principalSchema: "jh",
                        principalTable: "SchoolLessons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LessonProgress",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CurrentStep = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SchoolLinkDone = table.Column<bool>(type: "bit", nullable: false),
                    VideoDone = table.Column<bool>(type: "bit", nullable: false),
                    TryItDone = table.Column<bool>(type: "bit", nullable: false),
                    QuizAttempts = table.Column<int>(type: "int", nullable: false),
                    StartedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LessonProgress", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LessonProgress_Lessons_LessonId",
                        column: x => x.LessonId,
                        principalSchema: "jh",
                        principalTable: "Lessons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LessonProgress_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LessonQuestions",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Prompt = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Options = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CorrectOptionIndex = table.Column<int>(type: "int", nullable: false),
                    HelpIfWrong = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    IsSchoolLinked = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LessonQuestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LessonQuestions_Lessons_LessonId",
                        column: x => x.LessonId,
                        principalSchema: "jh",
                        principalTable: "Lessons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DiscoveryAnswers",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InterviewId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderIndex = table.Column<int>(type: "int", nullable: false),
                    QuestionText = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    QuestionSource = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    AnswerMode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Transcript = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    AskedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AnsweredUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscoveryAnswers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiscoveryAnswers_DiscoveryInterviews_InterviewId",
                        column: x => x.InterviewId,
                        principalSchema: "jh",
                        principalTable: "DiscoveryInterviews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DiscoveryRecommendations",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InterviewId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrackId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Rank = table.Column<int>(type: "int", nullable: false),
                    MatchPercent = table.Column<int>(type: "int", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscoveryRecommendations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiscoveryRecommendations_DiscoveryInterviews_InterviewId",
                        column: x => x.InterviewId,
                        principalSchema: "jh",
                        principalTable: "DiscoveryInterviews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DiscoveryRecommendations_Tracks_TrackId",
                        column: x => x.TrackId,
                        principalSchema: "jh",
                        principalTable: "Tracks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SimulationAttempts",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttemptNo = table.Column<int>(type: "int", nullable: false),
                    ScorePercent = table.Column<int>(type: "int", nullable: false),
                    Passed = table.Column<bool>(type: "bit", nullable: false),
                    AnswersJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CompletedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SimulationAttempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SimulationAttempts_JobApplications_JobApplicationId",
                        column: x => x.JobApplicationId,
                        principalSchema: "jh",
                        principalTable: "JobApplications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SimulationCertificates",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SimulationAttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CertificateCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IssuedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SimulationCertificates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SimulationCertificates_SimulationAttempts_SimulationAttemptId",
                        column: x => x.SimulationAttemptId,
                        principalSchema: "jh",
                        principalTable: "SimulationAttempts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ActivityEvents_SchoolId_CreatedUtc",
                schema: "jh",
                table: "ActivityEvents",
                columns: new[] { "SchoolId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ActivityEvents_StudentId_CreatedUtc",
                schema: "jh",
                table: "ActivityEvents",
                columns: new[] { "StudentId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Badges_Code",
                schema: "jh",
                table: "Badges",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiscoveryAnswers_InterviewId_OrderIndex",
                schema: "jh",
                table: "DiscoveryAnswers",
                columns: new[] { "InterviewId", "OrderIndex" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiscoveryInterviews_StudentId",
                schema: "jh",
                table: "DiscoveryInterviews",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscoveryRecommendations_InterviewId_Rank",
                schema: "jh",
                table: "DiscoveryRecommendations",
                columns: new[] { "InterviewId", "Rank" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiscoveryRecommendations_TrackId",
                schema: "jh",
                table: "DiscoveryRecommendations",
                column: "TrackId");

            migrationBuilder.CreateIndex(
                name: "IX_JobApplications_JobPostingId",
                schema: "jh",
                table: "JobApplications",
                column: "JobPostingId");

            migrationBuilder.CreateIndex(
                name: "IX_JobApplications_StudentId_JobPostingId",
                schema: "jh",
                table: "JobApplications",
                columns: new[] { "StudentId", "JobPostingId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JobPostings_TrackId",
                schema: "jh",
                table: "JobPostings",
                column: "TrackId");

            migrationBuilder.CreateIndex(
                name: "IX_LessonLinks_BadgeId",
                schema: "jh",
                table: "LessonLinks",
                column: "BadgeId");

            migrationBuilder.CreateIndex(
                name: "IX_LessonLinks_LessonId_SchoolLessonId",
                schema: "jh",
                table: "LessonLinks",
                columns: new[] { "LessonId", "SchoolLessonId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LessonLinks_SchoolLessonId",
                schema: "jh",
                table: "LessonLinks",
                column: "SchoolLessonId");

            migrationBuilder.CreateIndex(
                name: "IX_LessonProgress_LessonId",
                schema: "jh",
                table: "LessonProgress",
                column: "LessonId");

            migrationBuilder.CreateIndex(
                name: "IX_LessonProgress_StudentId_LessonId",
                schema: "jh",
                table: "LessonProgress",
                columns: new[] { "StudentId", "LessonId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LessonQuestions_LessonId",
                schema: "jh",
                table: "LessonQuestions",
                column: "LessonId");

            migrationBuilder.CreateIndex(
                name: "IX_Lessons_ModuleId",
                schema: "jh",
                table: "Lessons",
                column: "ModuleId");

            migrationBuilder.CreateIndex(
                name: "IX_MentorAssignments_MentorId",
                schema: "jh",
                table: "MentorAssignments",
                column: "MentorId");

            migrationBuilder.CreateIndex(
                name: "IX_MentorAssignments_StudentId",
                schema: "jh",
                table: "MentorAssignments",
                column: "StudentId",
                unique: true,
                filter: "[EndedUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Mentors_TrackId",
                schema: "jh",
                table: "Mentors",
                column: "TrackId");

            migrationBuilder.CreateIndex(
                name: "IX_Modules_TrackId",
                schema: "jh",
                table: "Modules",
                column: "TrackId");

            migrationBuilder.CreateIndex(
                name: "IX_Parents_StudentId",
                schema: "jh",
                table: "Parents",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_RecruitmentQuestions_JobPostingId",
                schema: "jh",
                table: "RecruitmentQuestions",
                column: "JobPostingId");

            migrationBuilder.CreateIndex(
                name: "IX_SimulationAttempts_JobApplicationId_AttemptNo",
                schema: "jh",
                table: "SimulationAttempts",
                columns: new[] { "JobApplicationId", "AttemptNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SimulationCertificates_CertificateCode",
                schema: "jh",
                table: "SimulationCertificates",
                column: "CertificateCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SimulationCertificates_SimulationAttemptId",
                schema: "jh",
                table: "SimulationCertificates",
                column: "SimulationAttemptId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Sprints_SquadId",
                schema: "jh",
                table: "Sprints",
                column: "SquadId",
                unique: true,
                filter: "[Status] = N'Active'");

            migrationBuilder.CreateIndex(
                name: "IX_SquadMembers_SquadId",
                schema: "jh",
                table: "SquadMembers",
                column: "SquadId");

            migrationBuilder.CreateIndex(
                name: "IX_SquadMembers_StudentId",
                schema: "jh",
                table: "SquadMembers",
                column: "StudentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Squads_SchoolId",
                schema: "jh",
                table: "Squads",
                column: "SchoolId");

            migrationBuilder.CreateIndex(
                name: "IX_SquadTasks_AssigneeStudentId",
                schema: "jh",
                table: "SquadTasks",
                column: "AssigneeStudentId");

            migrationBuilder.CreateIndex(
                name: "IX_SquadTasks_SprintId",
                schema: "jh",
                table: "SquadTasks",
                column: "SprintId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentBadges_BadgeId",
                schema: "jh",
                table: "StudentBadges",
                column: "BadgeId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentBadges_StudentId_BadgeId",
                schema: "jh",
                table: "StudentBadges",
                columns: new[] { "StudentId", "BadgeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Students_ActiveTrackId",
                schema: "jh",
                table: "Students",
                column: "ActiveTrackId");

            migrationBuilder.CreateIndex(
                name: "IX_Students_SchoolId",
                schema: "jh",
                table: "Students",
                column: "SchoolId");

            migrationBuilder.CreateIndex(
                name: "IX_Students_StudentRef",
                schema: "jh",
                table: "Students",
                column: "StudentRef",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentTracks_StudentId",
                schema: "jh",
                table: "StudentTracks",
                column: "StudentId",
                unique: true,
                filter: "[Status] = N'Active'");

            migrationBuilder.CreateIndex(
                name: "IX_StudentTracks_TrackId",
                schema: "jh",
                table: "StudentTracks",
                column: "TrackId");

            migrationBuilder.CreateIndex(
                name: "IX_TrackQuizAttempts_StudentId",
                schema: "jh",
                table: "TrackQuizAttempts",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_TrackQuizAttempts_TrackId",
                schema: "jh",
                table: "TrackQuizAttempts",
                column: "TrackId");

            migrationBuilder.CreateIndex(
                name: "IX_TrackQuizQuestions_TrackId",
                schema: "jh",
                table: "TrackQuizQuestions",
                column: "TrackId");

            migrationBuilder.CreateIndex(
                name: "IX_Tracks_Code",
                schema: "jh",
                table: "Tracks",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TrackVideos_TrackId",
                schema: "jh",
                table: "TrackVideos",
                column: "TrackId");

            migrationBuilder.CreateIndex(
                name: "IX_TrackVideoViews_StudentId_TrackVideoId",
                schema: "jh",
                table: "TrackVideoViews",
                columns: new[] { "StudentId", "TrackVideoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TrackVideoViews_TrackVideoId",
                schema: "jh",
                table: "TrackVideoViews",
                column: "TrackVideoId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                schema: "jh",
                table: "Users",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_XpTransactions_StudentId_Reason_SourceId",
                schema: "jh",
                table: "XpTransactions",
                columns: new[] { "StudentId", "Reason", "SourceId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ActivityEvents",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "DiscoveryAnswers",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "DiscoveryRecommendations",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "LessonLinks",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "LessonProgress",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "LessonQuestions",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "MentorAssignments",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "Parents",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "RecruitmentQuestions",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "SimulationCertificates",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "SquadMembers",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "SquadTasks",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "StudentBadges",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "StudentTracks",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "TrackQuizAttempts",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "TrackQuizQuestions",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "TrackVideoViews",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "XpTransactions",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "DiscoveryInterviews",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "SchoolLessons",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "Lessons",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "Mentors",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "SimulationAttempts",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "Sprints",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "Badges",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "TrackVideos",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "Modules",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "JobApplications",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "Squads",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "JobPostings",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "Students",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "Schools",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "Tracks",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "Users",
                schema: "jh");
        }
    }
}
