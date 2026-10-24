using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGapsSupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CustomRoleId",
                schema: "jh",
                table: "Users",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Agenda",
                schema: "jh",
                table: "MentorSessions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FollowUpPoints",
                schema: "jh",
                table: "MentorSessions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsNoShow",
                schema: "jh",
                table: "MentorSessions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "LearningGoals",
                schema: "jh",
                table: "MentorSessions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MeetingLink",
                schema: "jh",
                table: "MentorSessions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MentorNotes",
                schema: "jh",
                table: "MentorSessions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Topic",
                schema: "jh",
                table: "MentorSessions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BookingWindowWeeks",
                schema: "jh",
                table: "Mentors",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "MeetingLink",
                schema: "jh",
                table: "Mentors",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MentoringLevel",
                schema: "jh",
                table: "Mentors",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CurriculumLessons",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TitleAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TitleEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SummaryAr = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SummaryEn = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    OrderIndex = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CurriculumLessons", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CurriculumProblems",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TitleAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TitleEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    StatementAr = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    StatementEn = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    Difficulty = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Topic = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    StepsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Answer = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    AcceptedFormatsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    HintsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SimulationType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    SimulationParamsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OrderIndex = table.Column<int>(type: "int", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CurriculumProblems", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CurriculumUnits",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TeacherId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Subject = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Grade = table.Column<int>(type: "int", nullable: false),
                    TitleAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TitleEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DescriptionAr = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DescriptionEn = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    OrderIndex = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CurriculumUnits", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DirectMessages",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderRole = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Text = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReadUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DirectMessages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MentorSlots",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MentorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DayOfWeek = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    StartTime = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MentorSlots", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Notifications",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Link = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ExtraText = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReadUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notifications", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RolePermissions",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Area = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    CanView = table.Column<bool>(type: "bit", nullable: false),
                    CanEdit = table.Column<bool>(type: "bit", nullable: false),
                    CanDelete = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermissions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Roles",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    IsSystemRole = table.Column<bool>(type: "bit", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SessionFeedbacks",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MentorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Rating = table.Column<int>(type: "int", nullable: false),
                    Comment = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SessionFeedbacks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StudentProblemAttempts",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProblemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StepsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ErrorStep = table.Column<int>(type: "int", nullable: true),
                    Score = table.Column<int>(type: "int", nullable: false),
                    TimeSeconds = table.Column<int>(type: "int", nullable: false),
                    AttemptedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentProblemAttempts", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumLessons_UnitId_OrderIndex",
                schema: "jh",
                table: "CurriculumLessons",
                columns: new[] { "UnitId", "OrderIndex" });

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumProblems_LessonId_OrderIndex",
                schema: "jh",
                table: "CurriculumProblems",
                columns: new[] { "LessonId", "OrderIndex" });

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumUnits_Subject_Grade_OrderIndex",
                schema: "jh",
                table: "CurriculumUnits",
                columns: new[] { "Subject", "Grade", "OrderIndex" });

            migrationBuilder.CreateIndex(
                name: "IX_DirectMessages_RecipientId_ReadUtc",
                schema: "jh",
                table: "DirectMessages",
                columns: new[] { "RecipientId", "ReadUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DirectMessages_SenderId_RecipientId_CreatedUtc",
                schema: "jh",
                table: "DirectMessages",
                columns: new[] { "SenderId", "RecipientId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MentorSlots_MentorId_DayOfWeek_StartTime",
                schema: "jh",
                table: "MentorSlots",
                columns: new[] { "MentorId", "DayOfWeek", "StartTime" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_RecipientId_CreatedUtc",
                schema: "jh",
                table: "Notifications",
                columns: new[] { "RecipientId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_RecipientId_ReadUtc",
                schema: "jh",
                table: "Notifications",
                columns: new[] { "RecipientId", "ReadUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_RoleId_Area",
                schema: "jh",
                table: "RolePermissions",
                columns: new[] { "RoleId", "Area" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Roles_Name",
                schema: "jh",
                table: "Roles",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SessionFeedbacks_MentorId",
                schema: "jh",
                table: "SessionFeedbacks",
                column: "MentorId");

            migrationBuilder.CreateIndex(
                name: "IX_SessionFeedbacks_SessionId",
                schema: "jh",
                table: "SessionFeedbacks",
                column: "SessionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentProblemAttempts_StudentId_ProblemId",
                schema: "jh",
                table: "StudentProblemAttempts",
                columns: new[] { "StudentId", "ProblemId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CurriculumLessons",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "CurriculumProblems",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "CurriculumUnits",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "DirectMessages",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "MentorSlots",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "Notifications",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "RolePermissions",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "Roles",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "SessionFeedbacks",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "StudentProblemAttempts",
                schema: "jh");

            migrationBuilder.DropColumn(
                name: "CustomRoleId",
                schema: "jh",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Agenda",
                schema: "jh",
                table: "MentorSessions");

            migrationBuilder.DropColumn(
                name: "FollowUpPoints",
                schema: "jh",
                table: "MentorSessions");

            migrationBuilder.DropColumn(
                name: "IsNoShow",
                schema: "jh",
                table: "MentorSessions");

            migrationBuilder.DropColumn(
                name: "LearningGoals",
                schema: "jh",
                table: "MentorSessions");

            migrationBuilder.DropColumn(
                name: "MeetingLink",
                schema: "jh",
                table: "MentorSessions");

            migrationBuilder.DropColumn(
                name: "MentorNotes",
                schema: "jh",
                table: "MentorSessions");

            migrationBuilder.DropColumn(
                name: "Topic",
                schema: "jh",
                table: "MentorSessions");

            migrationBuilder.DropColumn(
                name: "BookingWindowWeeks",
                schema: "jh",
                table: "Mentors");

            migrationBuilder.DropColumn(
                name: "MeetingLink",
                schema: "jh",
                table: "Mentors");

            migrationBuilder.DropColumn(
                name: "MentoringLevel",
                schema: "jh",
                table: "Mentors");
        }
    }
}
