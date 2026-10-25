using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTeacherWorkspaceAndGrammarTopics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ClassChannelMessages",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderRole = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Text = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    IsBroadcast = table.Column<bool>(type: "bit", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassChannelMessages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClassChannelMessages_SchoolClasses_ClassId",
                        column: x => x.ClassId,
                        principalSchema: "jh",
                        principalTable: "SchoolClasses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GrammarCorrections",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PassageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TeacherId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Sentence = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    Word = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    AiRole = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    TeacherRole = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GrammarCorrections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GrammarCorrections_GrammarPassages_PassageId",
                        column: x => x.PassageId,
                        principalSchema: "jh",
                        principalTable: "GrammarPassages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GrammarTopics",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    TitleAr = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    TitleEn = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    DescriptionAr = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Roles = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    VideoUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    NotesJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Order = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GrammarTopics", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StudentNudges",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TeacherId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Text = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentNudges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentNudges_Teachers_TeacherId",
                        column: x => x.TeacherId,
                        principalSchema: "jh",
                        principalTable: "Teachers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TeacherEvents",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TeacherId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Location = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StartUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeacherEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TeacherEvents_Teachers_TeacherId",
                        column: x => x.TeacherId,
                        principalSchema: "jh",
                        principalTable: "Teachers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TeacherSettings",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingSlug = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    OfficeLocation = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    NotifyMessages = table.Column<bool>(type: "bit", nullable: false),
                    NotifySubmissions = table.Column<bool>(type: "bit", nullable: false),
                    NotifyQuestions = table.Column<bool>(type: "bit", nullable: false),
                    WeeklyDigest = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeacherSettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TeacherSettings_Teachers_Id",
                        column: x => x.Id,
                        principalSchema: "jh",
                        principalTable: "Teachers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClassChannelMessages_ClassId_CreatedUtc",
                schema: "jh",
                table: "ClassChannelMessages",
                columns: new[] { "ClassId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_GrammarCorrections_CreatedUtc",
                schema: "jh",
                table: "GrammarCorrections",
                column: "CreatedUtc");

            migrationBuilder.CreateIndex(
                name: "IX_GrammarCorrections_PassageId",
                schema: "jh",
                table: "GrammarCorrections",
                column: "PassageId");

            migrationBuilder.CreateIndex(
                name: "IX_GrammarTopics_Key",
                schema: "jh",
                table: "GrammarTopics",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentNudges_StudentId",
                schema: "jh",
                table: "StudentNudges",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentNudges_TeacherId_CreatedUtc",
                schema: "jh",
                table: "StudentNudges",
                columns: new[] { "TeacherId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TeacherEvents_ClassId_StartUtc",
                schema: "jh",
                table: "TeacherEvents",
                columns: new[] { "ClassId", "StartUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TeacherEvents_TeacherId_StartUtc",
                schema: "jh",
                table: "TeacherEvents",
                columns: new[] { "TeacherId", "StartUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TeacherSettings_BookingSlug",
                schema: "jh",
                table: "TeacherSettings",
                column: "BookingSlug",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClassChannelMessages",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "GrammarCorrections",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "GrammarTopics",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "StudentNudges",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "TeacherEvents",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "TeacherSettings",
                schema: "jh");
        }
    }
}
