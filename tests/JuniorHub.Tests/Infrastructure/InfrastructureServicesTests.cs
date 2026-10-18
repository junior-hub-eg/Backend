using System.ComponentModel.DataAnnotations;
using JuniorHub.Application.Abstractions;
using JuniorHub.Infrastructure.Email;
using JuniorHub.Infrastructure;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Persistence.Converters;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Tests.Infrastructure;

public sealed class InfrastructureServicesTests
{
    private static ServiceProvider BuildServices(string? connectionString) =>
        new ServiceCollection()
            .AddInfrastructure(new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { [$"ConnectionStrings:{DependencyInjection.ConnectionStringName}"] = connectionString })
                .Build())
            .BuildServiceProvider();

    [Fact]
    public void The_unit_of_work_is_the_db_context_of_the_same_scope()
    {
        using var services = BuildServices("Server=unused;Database=unused");
        using var scope = services.CreateScope();

        Assert.Same(scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>(), scope.ServiceProvider.GetRequiredService<IUnitOfWork>());
    }

    [Fact]
    public void A_missing_connection_string_is_reported_clearly_when_the_database_is_used()
    {
        using var services = BuildServices(null);
        using var scope = services.CreateScope();

        var ex = Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>().Model);
        Assert.Contains("ConnectionStrings__JuniorHub", ex.Message);
    }

    [Fact]
    public void Passwords_are_hashed_and_verified()
    {
        using var services = BuildServices(null);
        var hasher = services.GetRequiredService<IPasswordHasher>();

        var hash = hasher.Hash("JuniorHub2026!");

        Assert.NotEqual("JuniorHub2026!", hash);
        Assert.True(hasher.Verify(hash, "JuniorHub2026!"));
        Assert.False(hasher.Verify(hash, "wrong"));
    }

    [Fact]
    public void Dates_read_from_the_database_are_utc()
    {
        var converter = new UtcDateTimeConverter();
        var fromDb = (DateTime)converter.ConvertFromProvider(new DateTime(2026, 10, 17, 9, 0, 0, DateTimeKind.Unspecified))!;

        Assert.Equal(DateTimeKind.Utc, fromDb.Kind);
        Assert.Equal(9, fromDb.Hour);
    }

    [Fact]
    public void Enabled_smtp_requires_explicit_credentials()
    {
        var options = new SmtpOptions { Enabled = true, Host = "smtp.example.com", From = "no-reply@example.com" };
        var results = new List<ValidationResult>();

        var valid = Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);

        Assert.False(valid);
        Assert.Contains(results, result => result.MemberNames.Contains(nameof(SmtpOptions.UserName)));
        Assert.Contains(results, result => result.MemberNames.Contains(nameof(SmtpOptions.Password)));
    }

    [Fact]
    public void Enabled_sendgrid_requires_api_key_and_from_email()
    {
        var options = new SendGridOptions { Enabled = true };
        var results = new List<ValidationResult>();

        var valid = Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);

        Assert.False(valid);
        Assert.Contains(results, result => result.MemberNames.Contains(nameof(SendGridOptions.ApiKey)));
        Assert.Contains(results, result => result.MemberNames.Contains(nameof(SendGridOptions.FromEmail)));
    }
}
