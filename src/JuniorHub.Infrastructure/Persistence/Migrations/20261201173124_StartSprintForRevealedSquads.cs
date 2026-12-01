using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JuniorHub.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Data only. Squads filled through the admin "Add Member" button had their project revealed but no sprint, so no
    /// task could be added ("This squad has no active sprint yet"). Each revealed squad still in progress that has no
    /// sprint at all gets "Sprint 01", active from today (school day in Cairo) for 14 days, as a revealed squad gets now.
    /// </summary>
    public partial class StartSprintForRevealedSquads : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DECLARE @today date = CAST(SYSUTCDATETIME() AT TIME ZONE 'UTC' AT TIME ZONE 'Egypt Standard Time' AS date);
                INSERT INTO [jh].[Sprints] ([Id], [SquadId], [Name], [StartDate], [EndDate], [Status])
                SELECT NEWID(), s.[Id], N'Sprint 01', @today, DATEADD(day, 13, @today), N'Active'
                FROM [jh].[Squads] AS s
                WHERE s.[ProjectRevealedUtc] IS NOT NULL
                  AND s.[ProjectStatus] = N'InProgress'
                  AND NOT EXISTS (SELECT 1 FROM [jh].[Sprints] AS p WHERE p.[SquadId] = s.[Id]);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nothing: the sprints may hold tasks by now.
        }
    }
}
