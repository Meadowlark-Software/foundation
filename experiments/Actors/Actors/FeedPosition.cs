using System.Collections.Immutable;
using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>Represents how far a kind's events have been given, as it is saved beside the actors' states.</summary>
/// <param name="Stream">The name of the stream they are of, or <see langword="null"/> in one saved before that was kept, until a node reads on from it.</param>
/// <param name="Log">Which log they are of.</param>
/// <param name="Read">The last one that was given to all it was for, except those held before it.</param>
/// <param name="Revision">Which save this is, or 0 for one not saved yet.</param>
internal sealed record FeedPosition(string? Stream, string Log, ulong Read, ulong Revision)
{
    private const string StreamName = "stream";
    private const string LogName = "log";
    private const string LastName = "last";
    private const string ReadName = "read";
    private const string HeldName = "held";

    // No kind can have the name, so it is no actor's.
    private const string Readers = "=readers";

    /// <summary>Gets the keys that failed to handle an event, and the number of the first that each has still to handle.</summary>
    public ImmutableSortedDictionary<string, ulong> Held { get; init; } = ImmutableSortedDictionary.Create<string, ulong>(StringComparer.Ordinal);

    /// <summary>Gets the last event that all it was for have handled.</summary>
    public ulong Last => Held.Count == 0 ? Read : Math.Min(Read, Held.Values.Min() - 1);

    /// <summary>Gives what an actor knows an event by, to handle it once.</summary>
    public CommandId CommandOf(ulong number) => new($"{Stream}@{Log}", number);

    public static ActorPath PathOf(string kind) => ActorPath.TopLevel(Readers).Child(kind);

    public static bool IsPath(string path) => path.StartsWith($"/{Readers}/", StringComparison.Ordinal);

    public static async Task<FeedPosition?> LoadAsync(IActorStore store, string kind)
    {
        if (await store.LoadAsync(PathOf(kind)).ConfigureAwait(false) is not { Json: { } json, Revision: var revision })
        {
            return null;
        }

        using var document = JsonDocument.Parse(json, WireFrame.Strict);
        var last = document.RootElement.GetProperty(LastName).GetUInt64();
        var position = new FeedPosition(
            Stream: document.RootElement.TryGetProperty(StreamName, out var stream) ? stream.GetString() : null,
            Log: document.RootElement.GetProperty(LogName).GetString() ?? string.Empty,
            Read: document.RootElement.TryGetProperty(ReadName, out var read) ? read.GetUInt64() : last,
            Revision: revision);
        return document.RootElement.TryGetProperty(HeldName, out var held)
            ? position with { Held = position.Held.AddRange(held.EnumerateObject().Select(each => KeyValuePair.Create(each.Name, each.Value.GetUInt64()))) }
            : position;
    }

    /// <returns>The position as saved, or <see langword="null"/> when another reader saved its own since.</returns>
    public async Task<FeedPosition?> SaveAsync(IActorStore store, string kind)
    {
        var json = WireFrame.Write(json =>
        {
            json.WriteString(StreamName, Stream);
            json.WriteString(LogName, Log);

            // A build that knows of none that are held gives all from there again, which those that handled them pass over.
            json.WriteNumber(LastName, Last);
            if (Held.Count > 0)
            {
                json.WriteNumber(ReadName, Read);
                json.WriteStartObject(HeldName);
                foreach (var (key, number) in Held)
                {
                    json.WriteNumber(key, number);
                }

                json.WriteEndObject();
            }
        });
        return await store.SaveAsync(PathOf(kind), json, Revision).ConfigureAwait(false) is { } revision ? this with { Revision = revision } : null;
    }
}
