using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace JuniorHub.Infrastructure.Persistence;

/// <summary>
/// Used by the dotnet-ef tool to create migrations without starting the API or connecting to a database.
/// Applying migrations (dotnet ef database update) takes the connection string from --connection.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<JuniorHubDbContext>
{
    public JuniorHubDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<JuniorHubDbContext>()
            .UseSqlServer(sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", JuniorHubDbContext.Schema))
            .Options);
}
