using System.Buffers.Text;
using System.Text.Json;

namespace Meadowlark.Foundation.Persistence.Postgres.Paging;

/// <summary>Represents where a page ended: the last row's keys and the name of their order.</summary>
/// <remarks>It is not signed: it reveals nothing the rows do not, and a changed cursor only starts a page elsewhere.</remarks>
internal sealed record KeysetCursor<TSort, TKey>(string Order, TSort Sort, TKey Key)
{
    public string Write() => Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(this, JsonSerializerOptions.Web));

    /// <summary>Reads a cursor, or returns <see langword="null"/> if <paramref name="text"/> is not a cursor for <paramref name="order"/>.</summary>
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

    /// <summary>Determines whether Postgres accepts the value: it is not null and not text with a null character.</summary>
    private static bool CanBeHeld(object? value) => value switch
    {
        null => false,
        string text => !text.Contains('\0', StringComparison.Ordinal),
        _ => true,
    };

    /// <summary>Converts a <see cref="DateTimeOffset"/> to UTC, which Npgsql requires, and returns any other value unchanged.</summary>
    private static T InUtc<T>(T value) => value is DateTimeOffset time ? (T)(object)time.ToUniversalTime() : value;
}
