using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTrackLevels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Level",
                schema: "jh",
                table: "StudentTracks",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Beginner");

            migrationBuilder.AddColumn<string>(
                name: "Level",
                schema: "jh",
                table: "Lessons",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Beginner");

            migrationBuilder.AddColumn<string>(
                name: "Level",
                schema: "jh",
                table: "DiscoveryRecommendations",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Beginner");

            migrationBuilder.AddColumn<string>(
                name: "LevelReason",
                schema: "jh",
                table: "DiscoveryRecommendations",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Level",
                schema: "jh",
                table: "StudentTracks");

            migrationBuilder.DropColumn(
                name: "Level",
                schema: "jh",
                table: "Lessons");

            migrationBuilder.DropColumn(
                name: "Level",
                schema: "jh",
                table: "DiscoveryRecommendations");

            migrationBuilder.DropColumn(
                name: "LevelReason",
                schema: "jh",
                table: "DiscoveryRecommendations");
        }
    }
}
