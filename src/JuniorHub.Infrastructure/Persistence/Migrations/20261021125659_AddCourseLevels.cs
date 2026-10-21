using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCourseLevels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IconKey",
                schema: "jh",
                table: "Modules",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Summary",
                schema: "jh",
                table: "Modules",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "LevelExamAttempts",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Level = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Score = table.Column<int>(type: "int", nullable: false),
                    Total = table.Column<int>(type: "int", nullable: false),
                    Passed = table.Column<bool>(type: "bit", nullable: false),
                    SubmittedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LevelExamAttempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LevelExamAttempts_Modules_ModuleId",
                        column: x => x.ModuleId,
                        principalSchema: "jh",
                        principalTable: "Modules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LevelExamAttempts_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LevelExamAttempts_ModuleId",
                schema: "jh",
                table: "LevelExamAttempts",
                column: "ModuleId");

            migrationBuilder.CreateIndex(
                name: "IX_LevelExamAttempts_StudentId_ModuleId_Level",
                schema: "jh",
                table: "LevelExamAttempts",
                columns: new[] { "StudentId", "ModuleId", "Level" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LevelExamAttempts",
                schema: "jh");

            migrationBuilder.DropColumn(
                name: "IconKey",
                schema: "jh",
                table: "Modules");

            migrationBuilder.DropColumn(
                name: "Summary",
                schema: "jh",
                table: "Modules");
        }
    }
}
