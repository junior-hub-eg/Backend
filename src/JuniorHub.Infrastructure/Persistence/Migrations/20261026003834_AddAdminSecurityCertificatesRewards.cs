using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAdminSecurityCertificatesRewards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_UserId",
                schema: "jh",
                table: "RefreshTokens");

            migrationBuilder.AddColumn<string>(
                name: "CreatedByIp",
                schema: "jh",
                table: "RefreshTokens",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UserAgent",
                schema: "jh",
                table: "RefreshTokens",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedUtc",
                schema: "jh",
                table: "Badges",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "Description",
                schema: "jh",
                table: "Badges",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                schema: "jh",
                table: "Badges",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "Rarity",
                schema: "jh",
                table: "Badges",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Common");

            migrationBuilder.AddColumn<int>(
                name: "XpBonus",
                schema: "jh",
                table: "Badges",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "AdminAuditEntries",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActorName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ActorRole = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Action = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Module = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    TargetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StatusCode = table.Column<int>(type: "int", nullable: false),
                    Ip = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    UserAgent = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    Severity = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminAuditEntries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LoginAttempts",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Role = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Succeeded = table.Column<bool>(type: "bit", nullable: false),
                    FailureReason = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    AdminLogin = table.Column<bool>(type: "bit", nullable: false),
                    Ip = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    UserAgent = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoginAttempts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TrackCertificates",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrackId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CredentialId = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    RequestedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IssuedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IssuedById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RevokedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokeReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SquadId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Score = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    SignerName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    SignerTitle = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrackCertificates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrackCertificates_Squads_SquadId",
                        column: x => x.SquadId,
                        principalSchema: "jh",
                        principalTable: "Squads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TrackCertificates_Students_StudentId",
                        column: x => x.StudentId,
                        principalSchema: "jh",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TrackCertificates_Tracks_TrackId",
                        column: x => x.TrackId,
                        principalSchema: "jh",
                        principalTable: "Tracks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "XpRules",
                schema: "jh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Points = table.Column<int>(type: "int", nullable: false),
                    DailyLimit = table.Column<int>(type: "int", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_XpRules", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_UserId_RevokedUtc_ExpiresUtc",
                schema: "jh",
                table: "RefreshTokens",
                columns: new[] { "UserId", "RevokedUtc", "ExpiresUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AdminAuditEntries_ActorId_CreatedUtc",
                schema: "jh",
                table: "AdminAuditEntries",
                columns: new[] { "ActorId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AdminAuditEntries_CreatedUtc",
                schema: "jh",
                table: "AdminAuditEntries",
                column: "CreatedUtc");

            migrationBuilder.CreateIndex(
                name: "IX_AdminAuditEntries_Module_CreatedUtc",
                schema: "jh",
                table: "AdminAuditEntries",
                columns: new[] { "Module", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AdminAuditEntries_Severity_CreatedUtc",
                schema: "jh",
                table: "AdminAuditEntries",
                columns: new[] { "Severity", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_LoginAttempts_CreatedUtc",
                schema: "jh",
                table: "LoginAttempts",
                column: "CreatedUtc");

            migrationBuilder.CreateIndex(
                name: "IX_LoginAttempts_Succeeded_CreatedUtc",
                schema: "jh",
                table: "LoginAttempts",
                columns: new[] { "Succeeded", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_LoginAttempts_UserId_CreatedUtc",
                schema: "jh",
                table: "LoginAttempts",
                columns: new[] { "UserId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TrackCertificates_CredentialId",
                schema: "jh",
                table: "TrackCertificates",
                column: "CredentialId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TrackCertificates_SquadId",
                schema: "jh",
                table: "TrackCertificates",
                column: "SquadId");

            migrationBuilder.CreateIndex(
                name: "IX_TrackCertificates_Status",
                schema: "jh",
                table: "TrackCertificates",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_TrackCertificates_StudentId_TrackId_Kind",
                schema: "jh",
                table: "TrackCertificates",
                columns: new[] { "StudentId", "TrackId", "Kind" });

            migrationBuilder.CreateIndex(
                name: "IX_TrackCertificates_TrackId",
                schema: "jh",
                table: "TrackCertificates",
                column: "TrackId");

            migrationBuilder.CreateIndex(
                name: "IX_XpRules_Reason",
                schema: "jh",
                table: "XpRules",
                column: "Reason",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdminAuditEntries",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "LoginAttempts",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "TrackCertificates",
                schema: "jh");

            migrationBuilder.DropTable(
                name: "XpRules",
                schema: "jh");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_UserId_RevokedUtc_ExpiresUtc",
                schema: "jh",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "CreatedByIp",
                schema: "jh",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "UserAgent",
                schema: "jh",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "CreatedUtc",
                schema: "jh",
                table: "Badges");

            migrationBuilder.DropColumn(
                name: "Description",
                schema: "jh",
                table: "Badges");

            migrationBuilder.DropColumn(
                name: "IsActive",
                schema: "jh",
                table: "Badges");

            migrationBuilder.DropColumn(
                name: "Rarity",
                schema: "jh",
                table: "Badges");

            migrationBuilder.DropColumn(
                name: "XpBonus",
                schema: "jh",
                table: "Badges");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_UserId",
                schema: "jh",
                table: "RefreshTokens",
                column: "UserId");
        }
    }
}
