using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddConceptVideos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ConceptVideos",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    VideoUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Minutes = table.Column<int>(type: "int", nullable: false),
                    Transcript = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsAvailable = table.Column<bool>(type: "bit", nullable: false),
                    Order = table.Column<int>(type: "int", nullable: false),
                    SummaryArJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    SummaryEnJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConceptVideos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ConceptLessons",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TeacherId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SchoolId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConceptVideoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Subject = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Grade = table.Column<int>(type: "int", nullable: false),
                    Language = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    SummaryJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    LinkText = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    FromAi = table.Column<bool>(type: "bit", nullable: false),
                    QuestionsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PublishedUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConceptLessons", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConceptLessons_ConceptVideos_ConceptVideoId",
                        column: x => x.ConceptVideoId,
                        principalSchema: "jh",
                        principalTable: "ConceptVideos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConceptLessons_Teachers_TeacherId",
                        column: x => x.TeacherId,
                        principalSchema: "jh",
                        principalTable: "Teachers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConceptLessonChecks",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Correct = table.Column<int>(type: "int", nullable: false),
                    Total = table.Column<int>(type: "int", nullable: false),
                    AnswersJson = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    XpAwarded = table.Column<int>(type: "int", nullable: false),
                    AnsweredUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConceptLessonChecks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConceptLessonChecks_ConceptLessons_LessonId",
                        column: x => x.LessonId,
                        principalSchema: "jh",
                        principalTable: "ConceptLessons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConceptLessonChecks_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConceptLessonClasses",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConceptLessonClasses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConceptLessonClasses_ConceptLessons_LessonId",
                        column: x => x.LessonId,
                        principalSchema: "jh",
                        principalTable: "ConceptLessons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConceptLessonClasses_SchoolClasses_ClassId",
                        column: x => x.ClassId,
                        principalSchema: "jh",
                        principalTable: "SchoolClasses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ConceptLessonChecks_LessonId_StudentId",
                schema: "jh",
                table: "ConceptLessonChecks",
                columns: new[] { "LessonId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConceptLessonChecks_StudentId",
                schema: "jh",
                table: "ConceptLessonChecks",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_ConceptLessonClasses_ClassId",
                schema: "jh",
                table: "ConceptLessonClasses",
                column: "ClassId");

            migrationBuilder.CreateIndex(
                name: "IX_ConceptLessonClasses_LessonId_ClassId",
                schema: "jh",
                table: "ConceptLessonClasses",
                columns: new[] { "LessonId", "ClassId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConceptLessons_ConceptVideoId",
                schema: "jh",
                table: "ConceptLessons",
                column: "ConceptVideoId");

            migrationBuilder.CreateIndex(
                name: "IX_ConceptLessons_TeacherId_CreatedUtc",
                schema: "jh",
                table: "ConceptLessons",
                columns: new[] { "TeacherId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ConceptVideos_Key",
                schema: "jh",
                table: "ConceptVideos",
                column: "Key",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConceptLessonChecks",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "ConceptLessonClasses",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "ConceptLessons",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "ConceptVideos",
                schema: "jh");
        }
    }
}
