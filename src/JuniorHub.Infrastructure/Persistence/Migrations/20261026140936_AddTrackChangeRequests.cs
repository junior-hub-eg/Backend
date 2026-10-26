using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTrackChangeRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TrackChangeRequests",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CurrentTrackId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestedTrackId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Level = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DecidedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrackChangeRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrackChangeRequests_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TrackChangeRequests_Tracks_CurrentTrackId",
                        column: x => x.CurrentTrackId,
                        principalSchema: "jh",
                        principalTable: "Tracks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TrackChangeRequests_Tracks_RequestedTrackId",
                        column: x => x.RequestedTrackId,
                        principalSchema: "jh",
                        principalTable: "Tracks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TrackChangeRequests_CurrentTrackId",
                schema: "jh",
                table: "TrackChangeRequests",
                column: "CurrentTrackId");

            migrationBuilder.CreateIndex(
                name: "IX_TrackChangeRequests_RequestedTrackId",
                schema: "jh",
                table: "TrackChangeRequests",
                column: "RequestedTrackId");

            migrationBuilder.CreateIndex(
                name: "IX_TrackChangeRequests_Status_CreatedUtc",
                schema: "jh",
                table: "TrackChangeRequests",
                columns: new[] { "Status", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TrackChangeRequests_StudentId_Status",
                schema: "jh",
                table: "TrackChangeRequests",
                columns: new[] { "StudentId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TrackChangeRequests",
                schema: "jh");
        }
    }
}
