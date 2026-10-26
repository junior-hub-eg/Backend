using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    /// <summary>
    /// The short videos were taken back (26 Oct 2026): a database that added their columns (AddShortVideos, no longer in
    /// the code) drops them; any other database has nothing to do.
    /// </summary>
    public partial class RemoveShortVideos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF COL_LENGTH(N'jh.GrammarTopics', N'ShortVideoUrl') IS NOT NULL ALTER TABLE [jh].[GrammarTopics] DROP COLUMN [ShortVideoUrl];");
            migrationBuilder.Sql("IF COL_LENGTH(N'jh.CurriculumLessons', N'ShortVideoUrl') IS NOT NULL ALTER TABLE [jh].[CurriculumLessons] DROP COLUMN [ShortVideoUrl];");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
