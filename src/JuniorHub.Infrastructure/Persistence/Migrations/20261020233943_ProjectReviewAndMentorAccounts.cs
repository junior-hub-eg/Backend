using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProjectReviewAndMentorAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SquadMembers_StudentId",
                schema: "jh",
                table: "SquadMembers");

            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedUtc",
                schema: "jh",
                table: "Squads",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProjectStatus",
                schema: "jh",
                table: "Squads",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "InProgress");

            migrationBuilder.AddColumn<DateTime>(
                name: "LeftUtc",
                schema: "jh",
                table: "SquadMembers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedUtc",
                schema: "jh",
                table: "SquadMembers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SquadReviews",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SquadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MentorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Decision = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Feedback = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SquadReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SquadReviews_Mentors_MentorId",
                        column: x => x.MentorId,
                        principalSchema: "jh",
                        principalTable: "Mentors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SquadReviews_Squads_SquadId",
                        column: x => x.SquadId,
                        principalSchema: "jh",
                        principalTable: "Squads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SquadMembers_StudentId",
                schema: "jh",
                table: "SquadMembers",
                column: "StudentId",
                unique: true,
                filter: "[LeftUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SquadReviews_MentorId",
                schema: "jh",
                table: "SquadReviews",
                column: "MentorId");

            migrationBuilder.CreateIndex(
                name: "IX_SquadReviews_SquadId_CreatedUtc",
                schema: "jh",
                table: "SquadReviews",
                columns: new[] { "SquadId", "CreatedUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SquadReviews",
                schema: "jh");

            migrationBuilder.DropIndex(
                name: "IX_SquadMembers_StudentId",
                schema: "jh",
                table: "SquadMembers");

            migrationBuilder.DropColumn(
                name: "CompletedUtc",
                schema: "jh",
                table: "Squads");

            migrationBuilder.DropColumn(
                name: "ProjectStatus",
                schema: "jh",
                table: "Squads");

            migrationBuilder.DropColumn(
                name: "LeftUtc",
                schema: "jh",
                table: "SquadMembers");

            migrationBuilder.DropColumn(
                name: "SubmittedUtc",
                schema: "jh",
                table: "SquadMembers");

            migrationBuilder.CreateIndex(
                name: "IX_SquadMembers_StudentId",
                schema: "jh",
                table: "SquadMembers",
                column: "StudentId",
                unique: true);
        }
    }
}
