using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSquadWorkLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SquadWorkLinks",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SquadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SquadWorkLinks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SquadWorkLinks_Squads_SquadId",
                        column: x => x.SquadId,
                        principalSchema: "jh",
                        principalTable: "Squads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SquadWorkLinks_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SquadWorkLinks_SquadId_StudentId_Kind",
                schema: "jh",
                table: "SquadWorkLinks",
                columns: new[] { "SquadId", "StudentId", "Kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SquadWorkLinks_StudentId",
                schema: "jh",
                table: "SquadWorkLinks",
                column: "StudentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SquadWorkLinks",
                schema: "jh");
        }
    }
}
