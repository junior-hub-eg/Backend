using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSquadMonitor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "MonitorId",
                schema: "jh",
                table: "Squads",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Squads_MonitorId",
                schema: "jh",
                table: "Squads",
                column: "MonitorId");

            migrationBuilder.AddForeignKey(
                name: "FK_Squads_Mentors_MonitorId",
                schema: "jh",
                table: "Squads",
                column: "MonitorId",
                principalSchema: "jh",
                principalTable: "Mentors",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Squads that already exist get a random active mentor as their monitor (decision of 21 Oct 2026).
            migrationBuilder.Sql("""
                UPDATE s SET MonitorId = m.Id
                FROM jh.Squads AS s
                CROSS APPLY (SELECT TOP 1 x.Id FROM jh.Mentors AS x WHERE x.IsActive = 1 ORDER BY CHECKSUM(NEWID(), s.Id)) AS m
                WHERE s.MonitorId IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Squads_Mentors_MonitorId",
                schema: "jh",
                table: "Squads");

            migrationBuilder.DropIndex(
                name: "IX_Squads_MonitorId",
                schema: "jh",
                table: "Squads");

            migrationBuilder.DropColumn(
                name: "MonitorId",
                schema: "jh",
                table: "Squads");
        }
    }
}
