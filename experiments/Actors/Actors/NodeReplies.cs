using System.Collections.Concurrent;

namespace Meadowlark.Foundation.Actors;

/// <summary>The asks of one node awaiting replies from others, each under an ID its address carries.</summary>
internal sealed class NodeReplies
{
    private readonly ConcurrentDictionary<string, Action<WireReader>> _waiting = new(StringComparer.Ordinal);
    private readonly NodeLink _link;

    // A reply that was kept may come after this process ended and another took its name, whose asks must not pass for these.
    private readonly string _run = Guid.CreateVersion7().ToString("N");
    private long _last;

    public NodeReplies(NodeLink link)
    {
        _link = link;
    }

    /// <returns>The address, or <see langword="null"/> when nobody waits for the reply.</returns>
    public string? Export<TReply>(IReplyTo<TReply> reply, IWireValue<TReply> wire)
    {
        if (reply is NoAsker<TReply>)
        {
            return null;
        }

        // On a third node it is answered though the asker has the answer, as only the actor that was asked tells it apart.
        if (reply is FollowReplyTo<TReply> follower)
        {
            return Export(follower.Asker, wire);
        }

        // A request passed on to a third process keeps the first asker's address.
        if (reply is RemoteReplyTo<TReply> remote)
        {
            return remote.Address;
        }

        if (reply is not LocalReplyTo<TReply> { Ask: var ask })
        {
            throw new NotSupportedException($"Only the reply channel of an ask can cross to another process, not a {reply.GetType()}.");
        }

        var id = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{_run}-{Interlocked.Increment(ref _last)}");
        _waiting[id] = frame => Complete(ask, wire, frame);
        ask.WhenEnded(() => _waiting.TryRemove(id, out _));
        return $"{_link.Options.Name}/{id}";
    }

    public IReplyTo<TReply> Import<TReply>(string address, IWireValue<TReply> wire)
    {
        return address.Split('/') is [var node, var id]
            ? new RemoteReplyTo<TReply>(address, node, id, wire, _link)
            : throw new FormatException($"Expected a reply address, node/id, but was given '{address}'.");
    }

    /// <summary>Completes an ask, or drops a reply that came after it ended.</summary>
    /// <param name="id">The ask.</param>
    /// <param name="frame">Holds the reply, or why there is none.</param>
    public void Complete(string id, WireReader frame)
    {
        if (_waiting.TryRemove(id, out var complete))
        {
            complete(frame);
        }
        else
        {
            _link.CountDropped("late reply");
        }
    }

    private static void Complete<TReply>(PendingAsk<TReply> ask, IWireValue<TReply> wire, WireReader frame)
    {
        try
        {
            if (frame.Json.TryGetProperty(WireFrame.Answer, out var why))
            {
                ask.Refuse(WireValues.Enum<WireAnswer>().Read(new WireReader(why)));
            }
            else
            {
                ask.Complete(frame.Field(WireFrame.Value, wire));
            }
        }
#pragma warning disable CA1031 // Whatever is wrong with the reply is the asker's to see.
        catch (Exception error)
#pragma warning restore CA1031
        {
            ask.Fail(error);
        }
    }
}
