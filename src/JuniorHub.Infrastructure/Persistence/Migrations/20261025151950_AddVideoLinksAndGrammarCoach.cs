using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddVideoLinksAndGrammarCoach : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GrammarExercises",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TopicKey = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AnsweredUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Score = table.Column<int>(type: "int", nullable: true),
                    Total = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GrammarExercises", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GrammarExercises_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GrammarPassages",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ByTeacher = table.Column<bool>(type: "bit", nullable: false),
                    SchoolId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Grade = table.Column<int>(type: "int", nullable: true),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    SourceText = table.Column<string>(type: "nvarchar(3000)", maxLength: 3000, nullable: false),
                    SentencesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsPublished = table.Column<bool>(type: "bit", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PublishedUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GrammarPassages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GrammarProgress",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TopicKey = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Difficulty = table.Column<int>(type: "int", nullable: false),
                    RightSentences = table.Column<int>(type: "int", nullable: false),
                    WrongSentences = table.Column<int>(type: "int", nullable: false),
                    QuickCheckScore = table.Column<int>(type: "int", nullable: true),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GrammarProgress", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GrammarProgress_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "VideoSubjectLinks",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TeacherId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SchoolId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Grade = table.Column<int>(type: "int", nullable: false),
                    TrackVideoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Subject = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SummaryJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    LinkTitle = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    LinkText = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    QuestionsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VideoSubjectLinks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VideoSubjectLinks_Teachers_TeacherId",
                        column: x => x.TeacherId,
                        principalSchema: "jh",
                        principalTable: "Teachers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VideoSubjectLinks_TrackVideos_TrackVideoId",
                        column: x => x.TrackVideoId,
                        principalSchema: "jh",
                        principalTable: "TrackVideos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "VideoLinkChecks",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Correct = table.Column<int>(type: "int", nullable: false),
                    Total = table.Column<int>(type: "int", nullable: false),
                    AnswersJson = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AnsweredUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VideoLinkChecks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VideoLinkChecks_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VideoLinkChecks_VideoSubjectLinks_LinkId",
                        column: x => x.LinkId,
                        principalSchema: "jh",
                        principalTable: "VideoSubjectLinks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GrammarExercises_StudentId_CreatedUtc",
                schema: "jh",
                table: "GrammarExercises",
                columns: new[] { "StudentId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_GrammarPassages_OwnerId",
                schema: "jh",
                table: "GrammarPassages",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_GrammarPassages_SchoolId_Grade_IsPublished",
                schema: "jh",
                table: "GrammarPassages",
                columns: new[] { "SchoolId", "Grade", "IsPublished" });

            migrationBuilder.CreateIndex(
                name: "IX_GrammarProgress_StudentId_TopicKey",
                schema: "jh",
                table: "GrammarProgress",
                columns: new[] { "StudentId", "TopicKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VideoLinkChecks_LinkId_StudentId",
                schema: "jh",
                table: "VideoLinkChecks",
                columns: new[] { "LinkId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VideoLinkChecks_StudentId",
                schema: "jh",
                table: "VideoLinkChecks",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_VideoSubjectLinks_SchoolId_Grade_CreatedUtc",
                schema: "jh",
                table: "VideoSubjectLinks",
                columns: new[] { "SchoolId", "Grade", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_VideoSubjectLinks_TeacherId",
                schema: "jh",
                table: "VideoSubjectLinks",
                column: "TeacherId");

            migrationBuilder.CreateIndex(
                name: "IX_VideoSubjectLinks_TrackVideoId",
                schema: "jh",
                table: "VideoSubjectLinks",
                column: "TrackVideoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GrammarExercises",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "GrammarPassages",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "GrammarProgress",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "VideoLinkChecks",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "VideoSubjectLinks",
                schema: "jh");
        }
    }
}
