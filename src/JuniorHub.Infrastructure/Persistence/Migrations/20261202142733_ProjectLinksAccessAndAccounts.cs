using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProjectLinksAccessAndAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FigmaEmail",
                schema: "jh",
                table: "Students",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GithubUsername",
                schema: "jh",
                table: "Students",
                type: "nvarchar(39)",
                maxLength: 39,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Access",
                schema: "jh",
                table: "SquadWorkLinks",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "None");

            migrationBuilder.AddColumn<string>(
                name: "AccessNote",
                schema: "jh",
                table: "SquadWorkLinks",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AccessUpdatedUtc",
                schema: "jh",
                table: "SquadWorkLinks",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FigmaEmail",
                schema: "jh",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "GithubUsername",
                schema: "jh",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "Access",
                schema: "jh",
                table: "SquadWorkLinks");

            migrationBuilder.DropColumn(
                name: "AccessNote",
                schema: "jh",
                table: "SquadWorkLinks");

            migrationBuilder.DropColumn(
                name: "AccessUpdatedUtc",
                schema: "jh",
                table: "SquadWorkLinks");
        }
    }
}
