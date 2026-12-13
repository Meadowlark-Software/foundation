using System.Buffers.Text;
using System.Text.Json;

namespace Meadowlark.Foundation.Persistence.Postgres.Paging;

/// <summary>
/// Where a page ended, written for the address: the last row's keys, and the order they belong to. It says nothing the
/// rows themselves do not, so it is not signed; a changed cursor only starts a page elsewhere among rows the query allows.
/// </summary>
internal sealed record KeysetCursor<TSort, TKey>(string Order, TSort Sort, TKey Key)
{
    public string Write() => Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(this, JsonSerializerOptions.Web));

    /// <summary>The cursor <paramref name="text"/> holds, or null when it is not one written for <paramref name="order"/>.</summary>
    public static KeysetCursor<TSort, TKey>? Read(string text, string order)
    {
        try
        {
            var cursor = JsonSerializer.Deserialize<KeysetCursor<TSort, TKey>>(Base64Url.DecodeFromChars(text), JsonSerializerOptions.Web);
            return cursor is not null && cursor.Order == order && CanBeHeld(cursor.Sort) && CanBeHeld(cursor.Key)
                ? cursor with { Sort = InUtc(cursor.Sort), Key = InUtc(cursor.Key) }
                : null;
        }
        catch (Exception exception) when (exception is FormatException or JsonException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Whether Postgres can hold the value: not null, nor text with a null character, which it refuses.</summary>
    private static bool CanBeHeld(object? value) => value switch
    {
        null => false,
        string text => !text.Contains('\0', StringComparison.Ordinal),
        _ => true,
    };

    /// <summary>The same moment in UTC, as Npgsql writes a time only with no offset; any other value as it is.</summary>
    private static T InUtc<T>(T value) => value is DateTimeOffset time ? (T)(object)time.ToUniversalTime() : value;
}
