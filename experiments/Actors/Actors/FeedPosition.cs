using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>Represents how far a kind's events have been given, as it is saved beside the actors' states.</summary>
/// <param name="Stream">The name of the stream they are of, or <see langword="null"/> in one saved before that was kept, until a node reads on from it.</param>
/// <param name="Log">Which log they are of.</param>
/// <param name="Last">The last one that all it was for have handled.</param>
/// <param name="Revision">Which save this is, or 0 for one not saved yet.</param>
internal sealed record FeedPosition(string? Stream, string Log, ulong Last, ulong Revision)
{
    private const string StreamName = "stream";
    private const string LogName = "log";
    private const string LastName = "last";

    // No kind can have the name, so it is no actor's.
    private const string Readers = "=readers";

    public static ActorPath PathOf(string kind) => ActorPath.TopLevel(Readers).Child(kind);

    public static bool IsPath(string path) => path.StartsWith($"/{Readers}/", StringComparison.Ordinal);

    public static async Task<FeedPosition?> LoadAsync(IActorStore store, string kind)
    {
        if (await store.LoadAsync(PathOf(kind)).ConfigureAwait(false) is not { Json: { } json, Revision: var revision })
        {
            return null;
        }

        using var document = JsonDocument.Parse(json, WireFrame.Strict);
        return new FeedPosition(
            Stream: document.RootElement.TryGetProperty(StreamName, out var stream) ? stream.GetString() : null,
            Log: document.RootElement.GetProperty(LogName).GetString() ?? string.Empty,
            Last: document.RootElement.GetProperty(LastName).GetUInt64(),
            Revision: revision);
    }

    /// <returns>The position as saved, or <see langword="null"/> when another reader saved its own since.</returns>
    public async Task<FeedPosition?> SaveAsync(IActorStore store, string kind)
    {
        var json = WireFrame.Write(json =>
        {
            json.WriteString(StreamName, Stream);
            json.WriteString(LogName, Log);
            json.WriteNumber(LastName, Last);
        });
        return await store.SaveAsync(PathOf(kind), json, Revision).ConfigureAwait(false) is { } revision ? this with { Revision = revision } : null;
    }
}
