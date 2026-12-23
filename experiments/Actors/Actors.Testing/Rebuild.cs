using System.Text.Json;

namespace Meadowlark.Foundation.Actors.Testing;

/// <summary>Works a projection out again from the first event, and compares it with what it was.</summary>
/// <remarks>
/// Static: a function of its parameters. Here one actor handles all of a key's events in a row, whereas the one it is compared with
/// started again after each, so what either keeps outside its state makes a difference too.
/// </remarks>
internal static class Rebuild
{
    /// <param name="kind">The projection's kind.</param>
    /// <param name="reads">Which events it is given.</param>
    /// <param name="make">Makes the actor of a key.</param>
    /// <param name="events">All the events, each of which was handled.</param>
    /// <param name="kept">The state that is kept for each key.</param>
    /// <returns>A failure for each actor that is not as it was.</returns>
    public static IReadOnlyList<ActorFailure> Compare<TMessage, TKey>(
        ActorKind<TMessage, TKey> kind, EventReading<TKey> reads, Func<TKey, IProjection> make, IReadOnlyList<LoggedEvent> events, IReadOnlyDictionary<string, JsonElement> kept)
    {
        var actors = new Dictionary<string, IProjection>(StringComparer.Ordinal);
        var failures = new Dictionary<string, Exception>(StringComparer.Ordinal);
        foreach (var each in events)
        {
            var given = new GivenEvent(each.Json, each.Key, each.PublishedAt);
            foreach (var (name, key) in KeysOf(reads, given).Select(key => (kind.EncodeKey(key), key)).DistinctBy(each => each.Item1))
            {
                if (!actors.TryGetValue(name, out var actor))
                {
                    actors[name] = actor = make(key);
                }

                try
                {
                    actor.Apply(given);
                }
#pragma warning disable CA1031 // Whatever the handler throws is told to the test.
                catch (Exception error)
#pragma warning restore CA1031
                {
                    failures.TryAdd(name, error);
                }
            }
        }

        return
        [
            .. actors.Keys.Union(kept.Keys).Order(StringComparer.Ordinal)
                .Select(name => (Name: name, Error: failures.GetValueOrDefault(name) ?? Difference(kept.GetValueOrDefault(name), actors.GetValueOrDefault(name))))
                .Where(each => each.Error is not null)
                .Select(each => new ActorFailure(
                    ActorPath.TopLevel(kind.Name).Child(each.Name),
                    new InvalidOperationException(
                        $"'{kind.Name}/{each.Name}' is a projection, but came out otherwise when it was worked out again from the first event. "
                        + $"It may use only the events and its own state. {each.Error!.Message}", // Not null, as was just checked.
                        each.Error))),
        ];
    }

    private static IReadOnlyList<TKey> KeysOf<TKey>(EventReading<TKey> reads, GivenEvent given)
    {
        try
        {
            return [.. reads.KeysOf(given)];
        }
        catch (FormatException)
        {
            return []; // It has failed the test already.
        }
    }

    private static InvalidOperationException? Difference(JsonElement kept, IProjection? actor)
    {
        var again = actor is null ? default : StateOf(actor);
        var isSame = kept.ValueKind == again.ValueKind && (kept.ValueKind == JsonValueKind.Undefined || JsonElement.DeepEquals(kept, again));
        return isSame ? null : new InvalidOperationException($"It was {Show(kept)}, and is now {Show(again)}.");
    }

    private static JsonElement StateOf(IStateful actor)
    {
        using var document = JsonDocument.Parse(WireFrame.Write(json =>
        {
            json.WritePropertyName(SavedState.State);
            actor.WriteState(new WireWriter(json));
        }));
        return document.RootElement.GetProperty(SavedState.State).Clone();
    }

    private static string Show(JsonElement state) => state.ValueKind == JsonValueKind.Undefined ? "never given an event" : state.GetRawText();
}
