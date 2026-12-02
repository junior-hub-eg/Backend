using System.Reflection;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Tests.Infrastructure;

/// <summary>
/// Every async read of every repository, through the SQL Server provider against an address with no server. The API
/// tests use the in-memory provider, which runs any LINQ; on SQL Server an untranslatable query fails with
/// InvalidOperationException before connecting, while a translatable one fails only when it connects (SqlException).
/// </summary>
public sealed class RepositorySqlTranslationTests
{
    private const string NoServer = "Server=127.0.0.1,1;Database=none;User Id=none;Password=none;Connect Timeout=1;TrustServerCertificate=True";

    private static readonly Type[] Repositories = typeof(JuniorHubDbContext).Assembly.GetTypes()
        // An open generic repository (BaseRepository<T>) has no query of its own to check; its callers' types are covered.
        .Where(t => t is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }
            && t.Namespace == "JuniorHub.Infrastructure.Persistence.Repositories")
        .ToArray();

    public static TheoryData<string> Methods()
    {
        var data = new TheoryData<string>();
        foreach (var type in Repositories)
        foreach (var method in ReadMethods(type))
            data.Add($"{type.Name}.{method.Name}({string.Join(",", method.GetParameters().Select(p => p.ParameterType.Name))})");
        return data;
    }

    private static IEnumerable<MethodInfo> ReadMethods(Type type) =>
        type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => typeof(Task).IsAssignableFrom(m.ReturnType) && !m.Name.StartsWith("Save", StringComparison.Ordinal));

    private static object? Argument(Type type)
    {
        if (type == typeof(CancellationToken)) return CancellationToken.None;
        if (type == typeof(Guid)) return Guid.NewGuid();
        if (type == typeof(Guid?)) return Guid.NewGuid();
        if (type == typeof(string)) return "x";
        if (type == typeof(int)) return 1;
        if (type == typeof(bool)) return false;
        if (type == typeof(DateTime)) return DateTime.UtcNow;
        if (type == typeof(DateOnly)) return DateOnly.FromDateTime(DateTime.UtcNow);
        if (type.IsEnum) return Enum.GetValues(type).GetValue(0);
        if (Nullable.GetUnderlyingType(type) is { } inner) return Argument(inner);
        if (type.IsGenericType && type.GetGenericArguments() is [var item] && type.IsAssignableFrom(item.MakeArrayType()))
        {
            var array = Array.CreateInstance(item, 1);
            array.SetValue(Argument(item), 0);
            return array;
        }
        return type.IsValueType ? Activator.CreateInstance(type) : null;
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public async Task Translates_to_sql_server(string signature)
    {
        var services = new ServiceCollection()
            .AddDbContext<JuniorHubDbContext>(o => o.UseSqlServer(NoServer))
            .AddSingleton(TimeProvider.System)
            .AddSingleton<JuniorHub.Application.Chat.IChatLinkSigner>(new NoSigner())
            .AddSingleton(Microsoft.Extensions.Options.Options.Create(new JuniorHub.Application.Common.XpOptions()))
            .BuildServiceProvider();
        using var scope = services.CreateScope();

        var type = Repositories.Single(t => signature.StartsWith(t.Name + ".", StringComparison.Ordinal));
        var method = ReadMethods(type).Single(m =>
            signature == $"{type.Name}.{m.Name}({string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name))})");
        var repository = ActivatorUtilities.CreateInstance(scope.ServiceProvider, type);

        var error = await Record.ExceptionAsync(() => (Task)method.Invoke(repository, method.GetParameters().Select(p => Argument(p.ParameterType)).ToArray())!);

        // No error: the method answered without a query (for example an empty input).
        if (error is not null) Assert.True(error is SqlException, $"{signature}: {error.GetType().Name}: {error.Message}");
    }

    /// <summary>Repositories that build signed links (the task screenshot) need a signer; it is never called here.</summary>
    private sealed class NoSigner : JuniorHub.Application.Chat.IChatLinkSigner
    {
        public string Sign(Guid attachmentId, DateTime expiresUtc) => "";
        public bool IsValid(Guid attachmentId, long expires, string? signature, DateTime nowUtc) => false;
    }
}
