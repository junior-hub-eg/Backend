using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace JuniorHub.Infrastructure.Persistence.Converters;

/// <summary>
/// All timestamps are UTC (JH-DCS §2). SQL Server datetime2 has no time zone, so values come back
/// as Unspecified; mark them UTC on read. On write, convert Local values and treat Unspecified as UTC.
/// </summary>
public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    v => ToUtc(v),
    v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
{
    internal static DateTime ToUtc(DateTime value) =>
        value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
}

public sealed class NullableUtcDateTimeConverter() : ValueConverter<DateTime?, DateTime?>(
    v => v.HasValue ? UtcDateTimeConverter.ToUtc(v.Value) : v,
    v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
