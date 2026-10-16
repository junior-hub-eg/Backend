using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDiscoveryPaths : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StudentTracks_StudentId",
                schema: "jh",
                table: "StudentTracks");

            migrationBuilder.AddColumn<Guid>(
                name: "ChosenTrackId",
                schema: "jh",
                table: "DiscoveryInterviews",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Path",
                schema: "jh",
                table: "DiscoveryInterviews",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Unsure");

            migrationBuilder.CreateIndex(
                name: "IX_StudentTracks_StudentId_TrackId",
                schema: "jh",
                table: "StudentTracks",
                columns: new[] { "StudentId", "TrackId" },
                unique: true,
                filter: "[Status] = N'Active'");

            migrationBuilder.CreateIndex(
                name: "IX_DiscoveryInterviews_ChosenTrackId",
                schema: "jh",
                table: "DiscoveryInterviews",
                column: "ChosenTrackId");

            migrationBuilder.AddForeignKey(
                name: "FK_DiscoveryInterviews_Tracks_ChosenTrackId",
                schema: "jh",
                table: "DiscoveryInterviews",
                column: "ChosenTrackId",
                principalSchema: "jh",
                principalTable: "Tracks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DiscoveryInterviews_Tracks_ChosenTrackId",
                schema: "jh",
                table: "DiscoveryInterviews");

            migrationBuilder.DropIndex(
                name: "IX_StudentTracks_StudentId_TrackId",
                schema: "jh",
                table: "StudentTracks");

            migrationBuilder.DropIndex(
                name: "IX_DiscoveryInterviews_ChosenTrackId",
                schema: "jh",
                table: "DiscoveryInterviews");

            migrationBuilder.DropColumn(
                name: "ChosenTrackId",
                schema: "jh",
                table: "DiscoveryInterviews");

            migrationBuilder.DropColumn(
                name: "Path",
                schema: "jh",
                table: "DiscoveryInterviews");

            migrationBuilder.CreateIndex(
                name: "IX_StudentTracks_StudentId",
                schema: "jh",
                table: "StudentTracks",
                column: "StudentId",
                unique: true,
                filter: "[Status] = N'Active'");
        }
    }
}
