using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRolePermissionActions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CanApprove",
                schema: "jh",
                table: "RolePermissions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CanCreate",
                schema: "jh",
                table: "RolePermissions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CanExport",
                schema: "jh",
                table: "RolePermissions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Before, Edit covered adding too; the System Admin role always has every action.
            migrationBuilder.Sql("UPDATE [jh].[RolePermissions] SET [CanCreate] = [CanEdit];");
            migrationBuilder.Sql(
                "UPDATE p SET [CanView] = 1, [CanCreate] = 1, [CanEdit] = 1, [CanDelete] = 1, [CanApprove] = 1, [CanExport] = 1 " +
                "FROM [jh].[RolePermissions] p JOIN [jh].[Roles] r ON r.[Id] = p.[RoleId] WHERE r.[IsSystemRole] = 1 AND r.[Name] = N'System Admin';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CanApprove",
                schema: "jh",
                table: "RolePermissions");

            migrationBuilder.DropColumn(
                name: "CanCreate",
                schema: "jh",
                table: "RolePermissions");

            migrationBuilder.DropColumn(
                name: "CanExport",
                schema: "jh",
                table: "RolePermissions");
        }
    }
}
