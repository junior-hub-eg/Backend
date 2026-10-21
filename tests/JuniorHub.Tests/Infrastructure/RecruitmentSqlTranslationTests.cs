using JuniorHub.Domain.Enums;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Persistence.Repositories;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Tests.Infrastructure;

/// <summary>
/// The API tests use the in-memory provider, which runs any LINQ. These run the Recruitment queries through the SQL
/// Server provider against an address with no server: a query SQL Server cannot translate fails with
/// InvalidOperationException before any connection, while a translatable one fails only when it tries to connect.
/// </summary>
public sealed class RecruitmentSqlTranslationTests
{
    private static RecruitmentRepository Repository() => new(new JuniorHubDbContext(new DbContextOptionsBuilder<JuniorHubDbContext>()
        .UseSqlServer("Server=127.0.0.1,1;Database=none;User Id=none;Password=none;Connect Timeout=1;TrustServerCertificate=True")
        .Options));

    public static TheoryData<string> Queries => ["jobs", "job", "applications", "application", "code", "certificates", "certificate", "xp"];

    [Theory]
    [MemberData(nameof(Queries))]
    public async Task Translates_to_sql_server(string query)
    {
        var repository = Repository();
        var id = Guid.NewGuid();
        Func<Task> run = query switch
        {
            "jobs" => () => repository.GetJobsAsync(default),
            "job" => () => repository.GetJobAsync(id, default),
            "applications" => () => repository.GetApplicationsAsync(id, default),
            "application" => () => repository.GetApplicationAsync(id, id, default),
            "code" => () => repository.CertificateCodeExistsAsync("JH-SIM-AAAAAA", default),
            "certificates" => () => repository.GetCertificatesAsync(id, default),
            "certificate" => () => repository.GetCertificateAsync("jh-sim-aaaaaa", default),
            _ => () => repository.HasXpAsync(id, XpReason.SimulationCompleted, id, default),
        };

        var error = await Record.ExceptionAsync(run);

        Assert.IsType<SqlException>(error);
    }
}
