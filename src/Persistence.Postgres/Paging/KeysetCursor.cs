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
            return cursor is not null && cursor.Order == order && cursor.Sort is not null && cursor.Key is not null ? cursor : null;
        }
        catch (Exception exception) when (exception is FormatException or JsonException or NotSupportedException)
        {
            return null;
        }
    }
}
