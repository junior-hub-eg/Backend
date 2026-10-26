using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddShortVideos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ShortVideoUrl",
                schema: "jh",
                table: "GrammarTopics",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShortVideoUrl",
                schema: "jh",
                table: "CurriculumLessons",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ShortVideoUrl",
                schema: "jh",
                table: "GrammarTopics");

            migrationBuilder.DropColumn(
                name: "ShortVideoUrl",
                schema: "jh",
                table: "CurriculumLessons");
        }
    }
}
