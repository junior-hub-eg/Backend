using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InternWatchBlockedLeave : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BlockedReason",
                schema: "jh",
                table: "SquadTasks",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "BlockedUtc",
                schema: "jh",
                table: "SquadTasks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DueSoonRemindedUtc",
                schema: "jh",
                table: "SquadTasks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DueTodayRemindedUtc",
                schema: "jh",
                table: "SquadTasks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AtRiskSinceUtc",
                schema: "jh",
                table: "Squads",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RiskReasons",
                schema: "jh",
                table: "Squads",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "InactiveAlertedUtc",
                schema: "jh",
                table: "SquadMembers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "InactiveNudgedUtc",
                schema: "jh",
                table: "SquadMembers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "LeaveRequests",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SquadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    DecidedById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecisionNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DecidedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeaveRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LeaveRequests_Squads_SquadId",
                        column: x => x.SquadId,
                        principalSchema: "jh",
                        principalTable: "Squads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LeaveRequests_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_SquadId_Status",
                schema: "jh",
                table: "LeaveRequests",
                columns: new[] { "SquadId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_StudentId_StartDate",
                schema: "jh",
                table: "LeaveRequests",
                columns: new[] { "StudentId", "StartDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LeaveRequests",
                schema: "jh");

            migrationBuilder.DropColumn(
                name: "BlockedReason",
                schema: "jh",
                table: "SquadTasks");

            migrationBuilder.DropColumn(
                name: "BlockedUtc",
                schema: "jh",
                table: "SquadTasks");

            migrationBuilder.DropColumn(
                name: "DueSoonRemindedUtc",
                schema: "jh",
                table: "SquadTasks");

            migrationBuilder.DropColumn(
                name: "DueTodayRemindedUtc",
                schema: "jh",
                table: "SquadTasks");

            migrationBuilder.DropColumn(
                name: "AtRiskSinceUtc",
                schema: "jh",
                table: "Squads");

            migrationBuilder.DropColumn(
                name: "RiskReasons",
                schema: "jh",
                table: "Squads");

            migrationBuilder.DropColumn(
                name: "InactiveAlertedUtc",
                schema: "jh",
                table: "SquadMembers");

            migrationBuilder.DropColumn(
                name: "InactiveNudgedUtc",
                schema: "jh",
                table: "SquadMembers");
        }
    }
}
