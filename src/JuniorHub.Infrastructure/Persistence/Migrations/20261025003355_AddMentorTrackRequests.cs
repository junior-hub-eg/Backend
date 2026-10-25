using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMentorTrackRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The archive SQL of 25 Oct 2026 may have made a different [MentorTrackRequests] table on the live database: keep it as
            // [MentorTrackRequests_Archive] so this one can be created.
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[jh].[MentorTrackRequests]', N'U') IS NOT NULL AND COL_LENGTH(N'jh.MentorTrackRequests', N'Note') IS NULL
BEGIN
    EXEC sp_rename N'jh.MentorTrackRequests', N'MentorTrackRequests_Archive';
    IF OBJECT_ID(N'[jh].[PK_MentorTrackRequests]', N'PK') IS NOT NULL EXEC sp_rename N'jh.PK_MentorTrackRequests', N'PK_MentorTrackRequests_Archive', N'OBJECT';
END");

            migrationBuilder.CreateTable(
                name: "MentorTrackRequests",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MentorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrackId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DecidedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MentorTrackRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MentorTrackRequests_Mentors_MentorId",
                        column: x => x.MentorId,
                        principalSchema: "jh",
                        principalTable: "Mentors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MentorTrackRequests_Tracks_TrackId",
                        column: x => x.TrackId,
                        principalSchema: "jh",
                        principalTable: "Tracks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MentorTracks",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MentorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrackId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AddedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MentorTracks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MentorTracks_Mentors_MentorId",
                        column: x => x.MentorId,
                        principalSchema: "jh",
                        principalTable: "Mentors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MentorTracks_Tracks_TrackId",
                        column: x => x.TrackId,
                        principalSchema: "jh",
                        principalTable: "Tracks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MentorTrackRequests_MentorId_Status",
                schema: "jh",
                table: "MentorTrackRequests",
                columns: new[] { "MentorId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_MentorTrackRequests_Status_CreatedUtc",
                schema: "jh",
                table: "MentorTrackRequests",
                columns: new[] { "Status", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MentorTrackRequests_TrackId",
                schema: "jh",
                table: "MentorTrackRequests",
                column: "TrackId");

            migrationBuilder.CreateIndex(
                name: "IX_MentorTracks_MentorId_TrackId",
                schema: "jh",
                table: "MentorTracks",
                columns: new[] { "MentorId", "TrackId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MentorTracks_TrackId",
                schema: "jh",
                table: "MentorTracks",
                column: "TrackId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MentorTrackRequests",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "MentorTracks",
                schema: "jh");
        }
    }
}
