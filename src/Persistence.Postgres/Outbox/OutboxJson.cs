using System.Text.Json;

namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>How events are written to and read from an outbox's <c>payload</c> column.</summary>
/// <remarks>Static because it holds only the shared, read-only serializer options.</remarks>
internal static class OutboxJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}
