using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Eventus.AppServices.DataAccess.Converters;

/// <summary>
/// Stores <see cref="DateTime"/> values as UTC: values without a kind are treated as UTC,
/// local values are converted to UTC, read values are marked as UTC.
/// </summary>
internal sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    value => ToUtc(value),
    value => DateTime.SpecifyKind(value, DateTimeKind.Utc))
{
    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}