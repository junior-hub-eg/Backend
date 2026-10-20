using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MentorPerTrackAndSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MentorAssignments_StudentId",
                schema: "jh",
                table: "MentorAssignments");

            migrationBuilder.AddColumn<Guid>(
                name: "TrackId",
                schema: "jh",
                table: "MentorAssignments",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // Existing assignments belong to their mentor's track (decision of 21 Oct 2026: a mentor per track).
            migrationBuilder.Sql("""
                UPDATE a SET TrackId = m.TrackId
                FROM jh.MentorAssignments AS a
                JOIN jh.Mentors AS m ON m.Id = a.MentorId;
                """);

            migrationBuilder.CreateTable(
                name: "MentorSessions",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MentorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    StartsUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CancelledUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MentorSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MentorSessions_Mentors_MentorId",
                        column: x => x.MentorId,
                        principalSchema: "jh",
                        principalTable: "Mentors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MentorSessions_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MentorAssignments_StudentId_TrackId",
                schema: "jh",
                table: "MentorAssignments",
                columns: new[] { "StudentId", "TrackId" },
                unique: true,
                filter: "[EndedUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MentorAssignments_TrackId",
                schema: "jh",
                table: "MentorAssignments",
                column: "TrackId");

            migrationBuilder.CreateIndex(
                name: "IX_MentorSessions_MentorId_StartsUtc",
                schema: "jh",
                table: "MentorSessions",
                columns: new[] { "MentorId", "StartsUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MentorSessions_StudentId_StartsUtc",
                schema: "jh",
                table: "MentorSessions",
                columns: new[] { "StudentId", "StartsUtc" });

            migrationBuilder.AddForeignKey(
                name: "FK_MentorAssignments_Tracks_TrackId",
                schema: "jh",
                table: "MentorAssignments",
                column: "TrackId",
                principalSchema: "jh",
                principalTable: "Tracks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MentorAssignments_Tracks_TrackId",
                schema: "jh",
                table: "MentorAssignments");

            migrationBuilder.DropTable(
                name: "MentorSessions",
                schema: "jh");

            migrationBuilder.DropIndex(
                name: "IX_MentorAssignments_StudentId_TrackId",
                schema: "jh",
                table: "MentorAssignments");

            migrationBuilder.DropIndex(
                name: "IX_MentorAssignments_TrackId",
                schema: "jh",
                table: "MentorAssignments");

            migrationBuilder.DropColumn(
                name: "TrackId",
                schema: "jh",
                table: "MentorAssignments");

            migrationBuilder.CreateIndex(
                name: "IX_MentorAssignments_StudentId",
                schema: "jh",
                table: "MentorAssignments",
                column: "StudentId",
                unique: true,
                filter: "[EndedUtc] IS NULL");
        }
    }
}
