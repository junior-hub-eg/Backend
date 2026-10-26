using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProjectBrief : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AcceptanceCriteria",
                schema: "jh",
                table: "Projects",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Deliverables",
                schema: "jh",
                table: "Projects",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Goals",
                schema: "jh",
                table: "Projects",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Problem",
                schema: "jh",
                table: "Projects",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RequiredLinks",
                schema: "jh",
                table: "Projects",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Requirements",
                schema: "jh",
                table: "Projects",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "TargetUsers",
                schema: "jh",
                table: "Projects",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "UseCases",
                schema: "jh",
                table: "Projects",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AcceptanceCriteria",
                schema: "jh",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "Deliverables",
                schema: "jh",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "Goals",
                schema: "jh",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "Problem",
                schema: "jh",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "RequiredLinks",
                schema: "jh",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "Requirements",
                schema: "jh",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "TargetUsers",
                schema: "jh",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "UseCases",
                schema: "jh",
                table: "Projects");
        }
    }
}
