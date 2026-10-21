using System.Collections;
using System.Data.Common;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace JuniorHub.Tests.Infrastructure;

/// <summary>
/// Every query of the assistant's context through the SQL Server provider. RepositorySqlTranslationTests only reaches a
/// method's first query (it fails on connecting); here no connection is opened and every command answers one row of
/// placeholder values, so the reader goes on to its next query and each one must translate to SQL.
/// </summary>
public sealed class AssistantSqlTranslationTests
{
    private static JuniorHubDbContext NewContext() => new(new DbContextOptionsBuilder<JuniorHubDbContext>()
        .UseSqlServer("Server=unused;Database=unused")
        .AddInterceptors(new OneRowDatabase())
        .Options);

    [Fact]
    public async Task The_context_reader_translates_every_query()
    {
        await using var db = NewContext();

        var context = await new AssistantContextReader(db, TimeProvider.System).GetAsync(Guid.NewGuid(), CancellationToken.None);

        // Every part was read, so every query ran: the squad's sprint and tasks are the last ones.
        Assert.NotNull(context);
        Assert.NotNull(context.Squad?.Sprint);
        Assert.Single(context.Squad.MyTasks);
        Assert.NotNull(context.Mentor);
        Assert.Single(context.Recruitment.Applications);
    }

    [Fact]
    public async Task The_conversation_queries_translate()
    {
        await using var db = NewContext();
        var repository = new AssistantRepository(db);

        Assert.NotNull(await repository.GetAsync(Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None));
        Assert.Single(await repository.ListAsync(Guid.NewGuid(), 20, CancellationToken.None));
        Assert.Single(await repository.GetLessonTrackCodesAsync([Guid.NewGuid()], CancellationToken.None));
    }

    /// <summary>Opens no connection; every command reads one row where each column holds a placeholder value.</summary>
    private sealed class OneRowDatabase : DbCommandInterceptor, IDbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(new OneRowReader()));

        public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result) =>
            InterceptionResult<DbDataReader>.SuppressWithResult(new OneRowReader());

        public ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());

        public InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData, InterceptionResult result) =>
            InterceptionResult.Suppress();

        public ValueTask<InterceptionResult> ConnectionClosingAsync(DbConnection connection, ConnectionEventData eventData, InterceptionResult result) =>
            ValueTask.FromResult(InterceptionResult.Suppress());

        public InterceptionResult ConnectionClosing(DbConnection connection, ConnectionEventData eventData, InterceptionResult result) =>
            InterceptionResult.Suppress();
    }

    /// <summary>
    /// One row; text columns read "0", so enums stored as text read as their first value. Never null, so optional
    /// parts (squad, sprint, mentor) are present and their follow-up queries run too.
    /// </summary>
    private sealed class OneRowReader : DbDataReader
    {
        private int _row = -1;

        public override bool Read() => ++_row == 0;
        public override Task<bool> ReadAsync(CancellationToken cancellationToken) => Task.FromResult(Read());
        public override bool NextResult() => false;
        public override bool IsDBNull(int ordinal) => false;
        public override Task<bool> IsDBNullAsync(int ordinal, CancellationToken cancellationToken) => Task.FromResult(false);

        public override T GetFieldValue<T>(int ordinal) => (T)Placeholder(typeof(T), ordinal);
        public override object GetValue(int ordinal) => 0;

        private static object Placeholder(Type type, int ordinal) => (Nullable.GetUnderlyingType(type) ?? type) switch
        {
            var t when t == typeof(string) => "0",
            var t when t == typeof(Guid) => IdOf(ordinal), // the same on every read: EF reads keys more than once
            var t when t == typeof(bool) => false,
            var t when t == typeof(DateTime) => new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc),
            var t when t == typeof(DateOnly) => new DateOnly(2026, 10, 1),
            var t when t == typeof(TimeOnly) => new TimeOnly(9, 0),
            var t when t == typeof(DateTimeOffset) => new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero),
            var t when t == typeof(byte[]) => Array.Empty<byte>(),
            var t => Convert.ChangeType(0, t),
        };

        public override int FieldCount => 500;
        public override int Depth => 0;
        public override bool HasRows => true;
        public override bool IsClosed => false;
        public override int RecordsAffected => -1;
        public override object this[int ordinal] => GetValue(ordinal);
        public override object this[string name] => 0;
        public override bool GetBoolean(int ordinal) => false;
        public override byte GetByte(int ordinal) => 0;
        public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length) => 0;
        public override char GetChar(int ordinal) => '0';
        public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length) => 0;
        public override string GetDataTypeName(int ordinal) => "sql_variant";
        public override DateTime GetDateTime(int ordinal) => GetFieldValue<DateTime>(ordinal);
        public override decimal GetDecimal(int ordinal) => 0;
        public override double GetDouble(int ordinal) => 0;
        public override Type GetFieldType(int ordinal) => typeof(object);
        public override float GetFloat(int ordinal) => 0;
        public override Guid GetGuid(int ordinal) => IdOf(ordinal);

        private static Guid IdOf(int ordinal) => new(ordinal, 0, 0, new byte[8]);
        public override short GetInt16(int ordinal) => 0;
        public override int GetInt32(int ordinal) => 0;
        public override long GetInt64(int ordinal) => 0;
        public override string GetName(int ordinal) => $"c{ordinal}";
        public override int GetOrdinal(string name) => 0;
        public override string GetString(int ordinal) => "0";
        public override int GetValues(object[] values) => 0;
        public override IEnumerator GetEnumerator() => Array.Empty<object>().GetEnumerator();
    }
}
