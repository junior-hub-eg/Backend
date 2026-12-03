using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TaskDeadlinesAndEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DueUtc",
                schema: "jh",
                table: "SquadTasks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EvidenceImagePath",
                schema: "jh",
                table: "SquadTasks",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EvidenceUrl",
                schema: "jh",
                table: "SquadTasks",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExtensionUsed",
                schema: "jh",
                table: "SquadTasks",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ReturnComment",
                schema: "jh",
                table: "SquadTasks",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DueUtc",
                schema: "jh",
                table: "SquadTasks");

            migrationBuilder.DropColumn(
                name: "EvidenceImagePath",
                schema: "jh",
                table: "SquadTasks");

            migrationBuilder.DropColumn(
                name: "EvidenceUrl",
                schema: "jh",
                table: "SquadTasks");

            migrationBuilder.DropColumn(
                name: "ExtensionUsed",
                schema: "jh",
                table: "SquadTasks");

            migrationBuilder.DropColumn(
                name: "ReturnComment",
                schema: "jh",
                table: "SquadTasks");
        }
    }
}
