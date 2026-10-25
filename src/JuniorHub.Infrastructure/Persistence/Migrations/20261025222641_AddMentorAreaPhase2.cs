using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMentorAreaPhase2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "PasswordChangedUtc",
                schema: "jh",
                table: "Users",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaxSquads",
                schema: "jh",
                table: "Mentors",
                type: "int",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<int>(
                name: "MaxStudents",
                schema: "jh",
                table: "Mentors",
                type: "int",
                nullable: false,
                defaultValue: 40);

            migrationBuilder.CreateTable(
                name: "MentorAnnouncements",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MentorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Link = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Language = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    SquadIds = table.Column<string>(type: "nvarchar(800)", maxLength: 800, nullable: false),
                    IncludeMentees = table.Column<bool>(type: "bit", nullable: false),
                    SendAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SentUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RecipientCount = table.Column<int>(type: "int", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MentorAnnouncements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MentorAnnouncements_Mentors_MentorId",
                        column: x => x.MentorId,
                        principalSchema: "jh",
                        principalTable: "Mentors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MentorNotificationSettings",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MentorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NewSquad = table.Column<bool>(type: "bit", nullable: false),
                    Submission = table.Column<bool>(type: "bit", nullable: false),
                    Warning = table.Column<bool>(type: "bit", nullable: false),
                    ChatMessage = table.Column<bool>(type: "bit", nullable: false),
                    AdminReply = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MentorNotificationSettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MentorNotificationSettings_Mentors_MentorId",
                        column: x => x.MentorId,
                        principalSchema: "jh",
                        principalTable: "Mentors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MentorStudentNotes",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MentorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    IsShared = table.Column<bool>(type: "bit", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MentorStudentNotes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MentorStudentNotes_Mentors_MentorId",
                        column: x => x.MentorId,
                        principalSchema: "jh",
                        principalTable: "Mentors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MentorStudentNotes_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MentorTimeOffs",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MentorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RemovedUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MentorTimeOffs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MentorTimeOffs_Mentors_MentorId",
                        column: x => x.MentorId,
                        principalSchema: "jh",
                        principalTable: "Mentors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReportExports",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MentorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SquadId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Language = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportExports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReportExports_Mentors_MentorId",
                        column: x => x.MentorId,
                        principalSchema: "jh",
                        principalTable: "Mentors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MentorAnnouncementRecipients",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnnouncementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NotificationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MentorAnnouncementRecipients", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MentorAnnouncementRecipients_MentorAnnouncements_AnnouncementId",
                        column: x => x.AnnouncementId,
                        principalSchema: "jh",
                        principalTable: "MentorAnnouncements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MentorAnnouncementRecipients_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MentorAnnouncementRecipients_AnnouncementId_StudentId",
                schema: "jh",
                table: "MentorAnnouncementRecipients",
                columns: new[] { "AnnouncementId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MentorAnnouncementRecipients_StudentId",
                schema: "jh",
                table: "MentorAnnouncementRecipients",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_MentorAnnouncements_MentorId_CreatedUtc",
                schema: "jh",
                table: "MentorAnnouncements",
                columns: new[] { "MentorId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MentorAnnouncements_SentUtc_SendAtUtc",
                schema: "jh",
                table: "MentorAnnouncements",
                columns: new[] { "SentUtc", "SendAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MentorNotificationSettings_MentorId",
                schema: "jh",
                table: "MentorNotificationSettings",
                column: "MentorId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MentorStudentNotes_MentorId_StudentId_CreatedUtc",
                schema: "jh",
                table: "MentorStudentNotes",
                columns: new[] { "MentorId", "StudentId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MentorStudentNotes_StudentId",
                schema: "jh",
                table: "MentorStudentNotes",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_MentorTimeOffs_MentorId_StartDate",
                schema: "jh",
                table: "MentorTimeOffs",
                columns: new[] { "MentorId", "StartDate" });

            migrationBuilder.CreateIndex(
                name: "IX_ReportExports_MentorId_SquadId",
                schema: "jh",
                table: "ReportExports",
                columns: new[] { "MentorId", "SquadId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MentorAnnouncementRecipients",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "MentorNotificationSettings",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "MentorStudentNotes",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "MentorTimeOffs",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "ReportExports",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "MentorAnnouncements",
                schema: "jh");

            migrationBuilder.DropColumn(
                name: "PasswordChangedUtc",
                schema: "jh",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "MaxSquads",
                schema: "jh",
                table: "Mentors");

            migrationBuilder.DropColumn(
                name: "MaxStudents",
                schema: "jh",
                table: "Mentors");
        }
    }
}
