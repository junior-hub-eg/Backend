using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAdminReviewNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The archive SQL of 25 Oct 2026 may have made a different [Announcements] table on the live database: keep it as
            // [Announcements_Archive] so this one can be created.
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[jh].[Announcements]', N'U') IS NOT NULL AND COL_LENGTH(N'jh.Announcements', N'Audience') IS NULL
BEGIN
    EXEC sp_rename N'jh.Announcements', N'Announcements_Archive';
    IF OBJECT_ID(N'[jh].[PK_Announcements]', N'PK') IS NOT NULL EXEC sp_rename N'jh.PK_Announcements', N'PK_Announcements_Archive', N'OBJECT';
END");

            migrationBuilder.CreateTable(
                name: "Announcements",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    Audience = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    TrackId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsPinned = table.Column<bool>(type: "bit", nullable: false),
                    ExpiresUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Announcements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Announcements_Tracks_TrackId",
                        column: x => x.TrackId,
                        principalSchema: "jh",
                        principalTable: "Tracks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MentorChangeRequests",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrackId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CurrentMentorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestedMentorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DecidedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MentorChangeRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MentorChangeRequests_Mentors_CurrentMentorId",
                        column: x => x.CurrentMentorId,
                        principalSchema: "jh",
                        principalTable: "Mentors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MentorChangeRequests_Mentors_RequestedMentorId",
                        column: x => x.RequestedMentorId,
                        principalSchema: "jh",
                        principalTable: "Mentors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MentorChangeRequests_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MentorChangeRequests_Tracks_TrackId",
                        column: x => x.TrackId,
                        principalSchema: "jh",
                        principalTable: "Tracks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProjectUseCases",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SquadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Actor = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Preconditions = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    MainFlow = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    AcceptanceCriteria = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Role = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectUseCases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjectUseCases_Squads_SquadId",
                        column: x => x.SquadId,
                        principalSchema: "jh",
                        principalTable: "Squads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Announcements_Audience_CreatedUtc",
                schema: "jh",
                table: "Announcements",
                columns: new[] { "Audience", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Announcements_TrackId",
                schema: "jh",
                table: "Announcements",
                column: "TrackId");

            migrationBuilder.CreateIndex(
                name: "IX_MentorChangeRequests_CurrentMentorId",
                schema: "jh",
                table: "MentorChangeRequests",
                column: "CurrentMentorId");

            migrationBuilder.CreateIndex(
                name: "IX_MentorChangeRequests_RequestedMentorId",
                schema: "jh",
                table: "MentorChangeRequests",
                column: "RequestedMentorId");

            migrationBuilder.CreateIndex(
                name: "IX_MentorChangeRequests_Status_CreatedUtc",
                schema: "jh",
                table: "MentorChangeRequests",
                columns: new[] { "Status", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MentorChangeRequests_StudentId_Status",
                schema: "jh",
                table: "MentorChangeRequests",
                columns: new[] { "StudentId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_MentorChangeRequests_TrackId",
                schema: "jh",
                table: "MentorChangeRequests",
                column: "TrackId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectUseCases_SquadId_SortOrder",
                schema: "jh",
                table: "ProjectUseCases",
                columns: new[] { "SquadId", "SortOrder" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Announcements",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "MentorChangeRequests",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "ProjectUseCases",
                schema: "jh");
        }
    }
}
