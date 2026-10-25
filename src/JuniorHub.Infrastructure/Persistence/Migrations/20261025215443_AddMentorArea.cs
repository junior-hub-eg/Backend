using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMentorArea : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CheckStatus",
                schema: "jh",
                table: "SquadWorkLinks",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<DateTime>(
                name: "CheckedUtc",
                schema: "jh",
                table: "SquadWorkLinks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Goals",
                schema: "jh",
                table: "Squads",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "TechStack",
                schema: "jh",
                table: "Squads",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "AverageScore",
                schema: "jh",
                table: "SquadReviews",
                type: "decimal(3,1)",
                precision: 3,
                scale: 1,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Round",
                schema: "jh",
                table: "SquadReviews",
                type: "int",
                nullable: false,
                defaultValue: 1);

            // Reviews from before rounds: number them by date within each squad.
            migrationBuilder.Sql(@"
WITH numbered AS (SELECT [Round], ROW_NUMBER() OVER (PARTITION BY [SquadId] ORDER BY [CreatedUtc]) AS n FROM [jh].[SquadReviews])
UPDATE numbered SET [Round] = n;");

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedUtc",
                schema: "jh",
                table: "SquadReviews",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MentorReports",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MentorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SquadId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Category = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AdminReply = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    RepliedById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RepliedUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MentorReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MentorReports_Mentors_MentorId",
                        column: x => x.MentorId,
                        principalSchema: "jh",
                        principalTable: "Mentors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MentorReports_Squads_SquadId",
                        column: x => x.SquadId,
                        principalSchema: "jh",
                        principalTable: "Squads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MentorReports_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProjectDeliverables",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SquadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectDeliverables", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjectDeliverables_Squads_SquadId",
                        column: x => x.SquadId,
                        principalSchema: "jh",
                        principalTable: "Squads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SprintDateChangeRequests",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SquadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SprintId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MentorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CurrentEndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ProposedEndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DecidedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DecisionNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SprintDateChangeRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SprintDateChangeRequests_Mentors_MentorId",
                        column: x => x.MentorId,
                        principalSchema: "jh",
                        principalTable: "Mentors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SprintDateChangeRequests_Sprints_SprintId",
                        column: x => x.SprintId,
                        principalSchema: "jh",
                        principalTable: "Sprints",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SprintDateChangeRequests_Squads_SquadId",
                        column: x => x.SquadId,
                        principalSchema: "jh",
                        principalTable: "Squads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SquadDelays",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SquadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SprintId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MentorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SquadDelays", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SquadDelays_Mentors_MentorId",
                        column: x => x.MentorId,
                        principalSchema: "jh",
                        principalTable: "Mentors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SquadDelays_Sprints_SprintId",
                        column: x => x.SprintId,
                        principalSchema: "jh",
                        principalTable: "Sprints",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SquadDelays_Squads_SquadId",
                        column: x => x.SquadId,
                        principalSchema: "jh",
                        principalTable: "Squads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SquadReviewDrafts",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SquadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MentorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Decision = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Feedback = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SquadReviewDrafts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SquadReviewDrafts_Mentors_MentorId",
                        column: x => x.MentorId,
                        principalSchema: "jh",
                        principalTable: "Mentors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SquadReviewDrafts_Squads_SquadId",
                        column: x => x.SquadId,
                        principalSchema: "jh",
                        principalTable: "Squads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StudentReviews",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SquadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MentorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Round = table.Column<int>(type: "int", nullable: false),
                    QualityOfWork = table.Column<int>(type: "int", nullable: true),
                    DeliveredOnTime = table.Column<int>(type: "int", nullable: true),
                    Teamwork = table.Column<int>(type: "int", nullable: true),
                    Communication = table.Column<int>(type: "int", nullable: true),
                    RoleSkills = table.Column<int>(type: "int", nullable: true),
                    Strengths = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ToImprove = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ShareWithStudent = table.Column<bool>(type: "bit", nullable: false),
                    IsDone = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SubmittedUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentReviews_Mentors_MentorId",
                        column: x => x.MentorId,
                        principalSchema: "jh",
                        principalTable: "Mentors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentReviews_Squads_SquadId",
                        column: x => x.SquadId,
                        principalSchema: "jh",
                        principalTable: "Squads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentReviews_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MentorReports_MentorId_CreatedUtc",
                schema: "jh",
                table: "MentorReports",
                columns: new[] { "MentorId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MentorReports_RepliedUtc",
                schema: "jh",
                table: "MentorReports",
                column: "RepliedUtc");

            migrationBuilder.CreateIndex(
                name: "IX_MentorReports_SquadId",
                schema: "jh",
                table: "MentorReports",
                column: "SquadId");

            migrationBuilder.CreateIndex(
                name: "IX_MentorReports_StudentId",
                schema: "jh",
                table: "MentorReports",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectDeliverables_SquadId_SortOrder",
                schema: "jh",
                table: "ProjectDeliverables",
                columns: new[] { "SquadId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_SprintDateChangeRequests_MentorId",
                schema: "jh",
                table: "SprintDateChangeRequests",
                column: "MentorId");

            migrationBuilder.CreateIndex(
                name: "IX_SprintDateChangeRequests_SprintId",
                schema: "jh",
                table: "SprintDateChangeRequests",
                column: "SprintId");

            migrationBuilder.CreateIndex(
                name: "IX_SprintDateChangeRequests_SquadId",
                schema: "jh",
                table: "SprintDateChangeRequests",
                column: "SquadId");

            migrationBuilder.CreateIndex(
                name: "IX_SprintDateChangeRequests_Status_CreatedUtc",
                schema: "jh",
                table: "SprintDateChangeRequests",
                columns: new[] { "Status", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SquadDelays_MentorId",
                schema: "jh",
                table: "SquadDelays",
                column: "MentorId");

            migrationBuilder.CreateIndex(
                name: "IX_SquadDelays_SprintId",
                schema: "jh",
                table: "SquadDelays",
                column: "SprintId");

            migrationBuilder.CreateIndex(
                name: "IX_SquadDelays_SquadId_CreatedUtc",
                schema: "jh",
                table: "SquadDelays",
                columns: new[] { "SquadId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SquadReviewDrafts_MentorId",
                schema: "jh",
                table: "SquadReviewDrafts",
                column: "MentorId");

            migrationBuilder.CreateIndex(
                name: "IX_SquadReviewDrafts_SquadId_MentorId",
                schema: "jh",
                table: "SquadReviewDrafts",
                columns: new[] { "SquadId", "MentorId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentReviews_MentorId_UpdatedUtc",
                schema: "jh",
                table: "StudentReviews",
                columns: new[] { "MentorId", "UpdatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentReviews_SquadId_Round_StudentId",
                schema: "jh",
                table: "StudentReviews",
                columns: new[] { "SquadId", "Round", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentReviews_StudentId",
                schema: "jh",
                table: "StudentReviews",
                column: "StudentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MentorReports",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "ProjectDeliverables",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "SprintDateChangeRequests",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "SquadDelays",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "SquadReviewDrafts",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "StudentReviews",
                schema: "jh");

            migrationBuilder.DropColumn(
                name: "CheckStatus",
                schema: "jh",
                table: "SquadWorkLinks");

            migrationBuilder.DropColumn(
                name: "CheckedUtc",
                schema: "jh",
                table: "SquadWorkLinks");

            migrationBuilder.DropColumn(
                name: "Goals",
                schema: "jh",
                table: "Squads");

            migrationBuilder.DropColumn(
                name: "TechStack",
                schema: "jh",
                table: "Squads");

            migrationBuilder.DropColumn(
                name: "AverageScore",
                schema: "jh",
                table: "SquadReviews");

            migrationBuilder.DropColumn(
                name: "Round",
                schema: "jh",
                table: "SquadReviews");

            migrationBuilder.DropColumn(
                name: "SubmittedUtc",
                schema: "jh",
                table: "SquadReviews");
        }
    }
}
