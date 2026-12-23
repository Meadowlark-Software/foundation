using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>The askers kept by the handler running now. The state must hold each, or nobody could reply to it.</summary>
internal sealed class OwedReplies
{
    private readonly HashSet<string> _kept = new(StringComparer.Ordinal);

    public void Add(string asker) => _kept.Add(asker);

    /// <summary>Notes that an asker was replied to.</summary>
    public void Settle(string asker) => _kept.Remove(asker);

    public void Clear() => _kept.Clear();

    /// <exception cref="InvalidOperationException">The state does not hold one.</exception>
    public void CheckHeldBy(IStateful actor, ActorPath path)
    {
        if (_kept.Count == 0)
        {
            return;
        }

        var state = WireFrame.WriteValue(json => actor.WriteState(new WireWriter(json)));
        if (_kept.Any(asker => state.AsSpan().IndexOf(JsonEncodedText.Encode(asker).EncodedUtf8Bytes) < 0))
        {
            throw new InvalidOperationException(
                $"'{path}' kept who asked, but its state does not hold them, so nobody could reply; put what {nameof(IActorContext<>.Keep)} returns in the state.");
        }
    }
}
