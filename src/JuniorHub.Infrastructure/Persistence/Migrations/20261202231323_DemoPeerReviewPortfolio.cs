using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DemoPeerReviewPortfolio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "PortfolioPublic",
                schema: "jh",
                table: "Students",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "PortfolioSlug",
                schema: "jh",
                table: "Students",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DemoVideoById",
                schema: "jh",
                table: "Squads",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DemoVideoUrl",
                schema: "jh",
                table: "Squads",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DemoVideoUtc",
                schema: "jh",
                table: "Squads",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PeerReviews",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SquadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReviewerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RevieweeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Teamwork = table.Column<int>(type: "int", nullable: false),
                    Communication = table.Column<int>(type: "int", nullable: false),
                    Delivery = table.Column<int>(type: "int", nullable: false),
                    Comment = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PeerReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PeerReviews_Squads_SquadId",
                        column: x => x.SquadId,
                        principalSchema: "jh",
                        principalTable: "Squads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PeerReviews_Students_RevieweeId",
                        column: x => x.RevieweeId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PeerReviews_Students_ReviewerId",
                        column: x => x.ReviewerId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Students_PortfolioSlug",
                schema: "jh",
                table: "Students",
                column: "PortfolioSlug",
                unique: true,
                filter: "[PortfolioSlug] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PeerReviews_RevieweeId",
                schema: "jh",
                table: "PeerReviews",
                column: "RevieweeId");

            migrationBuilder.CreateIndex(
                name: "IX_PeerReviews_ReviewerId",
                schema: "jh",
                table: "PeerReviews",
                column: "ReviewerId");

            migrationBuilder.CreateIndex(
                name: "IX_PeerReviews_SquadId_RevieweeId",
                schema: "jh",
                table: "PeerReviews",
                columns: new[] { "SquadId", "RevieweeId" });

            migrationBuilder.CreateIndex(
                name: "IX_PeerReviews_SquadId_ReviewerId_RevieweeId",
                schema: "jh",
                table: "PeerReviews",
                columns: new[] { "SquadId", "ReviewerId", "RevieweeId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PeerReviews",
                schema: "jh");

            migrationBuilder.DropIndex(
                name: "IX_Students_PortfolioSlug",
                schema: "jh",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "PortfolioPublic",
                schema: "jh",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "PortfolioSlug",
                schema: "jh",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "DemoVideoById",
                schema: "jh",
                table: "Squads");

            migrationBuilder.DropColumn(
                name: "DemoVideoUrl",
                schema: "jh",
                table: "Squads");

            migrationBuilder.DropColumn(
                name: "DemoVideoUtc",
                schema: "jh",
                table: "Squads");
        }
    }
}
