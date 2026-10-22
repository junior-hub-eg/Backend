using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SquadSeatsAndChat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ProjectRevealedUtc",
                schema: "jh",
                table: "Squads",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Seats",
                schema: "jh",
                table: "Squads",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            // Squads formed before seats already work on their project: it counts as revealed.
            migrationBuilder.Sql("UPDATE [jh].[Squads] SET [ProjectRevealedUtc] = SYSUTCDATETIME() WHERE [ProjectRevealedUtc] IS NULL;");

            migrationBuilder.CreateTable(
                name: "SquadChatMessages",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SquadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Body = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    SentUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SquadChatMessages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SquadChatMessages_Squads_SquadId",
                        column: x => x.SquadId,
                        principalSchema: "jh",
                        principalTable: "Squads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SquadChatReads",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SquadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReaderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PartnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LastReadUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SquadChatReads", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SquadChatReads_Squads_SquadId",
                        column: x => x.SquadId,
                        principalSchema: "jh",
                        principalTable: "Squads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SquadChatMessages_SquadId_RecipientId_SentUtc",
                schema: "jh",
                table: "SquadChatMessages",
                columns: new[] { "SquadId", "RecipientId", "SentUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SquadChatMessages_SquadId_SenderId_SentUtc",
                schema: "jh",
                table: "SquadChatMessages",
                columns: new[] { "SquadId", "SenderId", "SentUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SquadChatReads_SquadId_ReaderId_PartnerId",
                schema: "jh",
                table: "SquadChatReads",
                columns: new[] { "SquadId", "ReaderId", "PartnerId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SquadChatMessages",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "SquadChatReads",
                schema: "jh");

            migrationBuilder.DropColumn(
                name: "ProjectRevealedUtc",
                schema: "jh",
                table: "Squads");

            migrationBuilder.DropColumn(
                name: "Seats",
                schema: "jh",
                table: "Squads");
        }
    }
}
