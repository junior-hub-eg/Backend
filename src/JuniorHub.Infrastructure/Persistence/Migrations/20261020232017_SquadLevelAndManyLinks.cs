using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SquadLevelAndManyLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SquadWorkLinks_SquadId_StudentId_Kind",
                schema: "jh",
                table: "SquadWorkLinks");

            migrationBuilder.AddColumn<string>(
                name: "Level",
                schema: "jh",
                table: "Squads",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                // Squads formed before levels were tracked are Beginner squads.
                defaultValue: "Beginner");

            migrationBuilder.CreateIndex(
                name: "IX_SquadWorkLinks_SquadId_StudentId",
                schema: "jh",
                table: "SquadWorkLinks",
                columns: new[] { "SquadId", "StudentId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SquadWorkLinks_SquadId_StudentId",
                schema: "jh",
                table: "SquadWorkLinks");

            migrationBuilder.DropColumn(
                name: "Level",
                schema: "jh",
                table: "Squads");

            migrationBuilder.CreateIndex(
                name: "IX_SquadWorkLinks_SquadId_StudentId_Kind",
                schema: "jh",
                table: "SquadWorkLinks",
                columns: new[] { "SquadId", "StudentId", "Kind" },
                unique: true);
        }
    }
}
