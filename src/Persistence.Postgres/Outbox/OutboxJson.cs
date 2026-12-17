using System.Text.Json;

namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

// Static because it holds only the shared, read-only serializer options.

/// <summary>Provides the serializer options for an outbox's <c>payload</c> column.</summary>
internal static class OutboxJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}
