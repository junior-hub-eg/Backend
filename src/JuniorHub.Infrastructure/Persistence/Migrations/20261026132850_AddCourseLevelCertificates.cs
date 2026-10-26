using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCourseLevelCertificates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Level",
                schema: "jh",
                table: "TrackCertificates",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModuleId",
                schema: "jh",
                table: "TrackCertificates",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TrackCertificates_ModuleId",
                schema: "jh",
                table: "TrackCertificates",
                column: "ModuleId");

            migrationBuilder.AddForeignKey(
                name: "FK_TrackCertificates_Modules_ModuleId",
                schema: "jh",
                table: "TrackCertificates",
                column: "ModuleId",
                principalSchema: "jh",
                principalTable: "Modules",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TrackCertificates_Modules_ModuleId",
                schema: "jh",
                table: "TrackCertificates");

            migrationBuilder.DropIndex(
                name: "IX_TrackCertificates_ModuleId",
                schema: "jh",
                table: "TrackCertificates");

            migrationBuilder.DropColumn(
                name: "Level",
                schema: "jh",
                table: "TrackCertificates");

            migrationBuilder.DropColumn(
                name: "ModuleId",
                schema: "jh",
                table: "TrackCertificates");
        }
    }
}
