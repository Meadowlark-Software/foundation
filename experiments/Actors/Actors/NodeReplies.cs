using System.Collections.Concurrent;
using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>The asks of one node awaiting replies from others, each under an ID its address carries.</summary>
internal sealed class NodeReplies : IReplyDirectory
{
    private readonly ConcurrentDictionary<string, Action<JsonElement>> _waiting = new(StringComparer.Ordinal);
    private readonly NodeLink _link;
    private long _last;

    public NodeReplies(NodeLink link)
    {
        _link = link;
    }

    public string Export<TReply>(IReplyTo<TReply> reply, IWireValue<TReply> wire)
    {
        // A request passed on to a third process keeps the first asker's address.
        if (reply is RemoteReplyTo<TReply> remote)
        {
            return remote.Address;
        }

        if (reply is not TaskReply<TReply> asked)
        {
            throw new NotSupportedException($"Only the reply channel of an ask can cross to another process, not a {reply.GetType()}.");
        }

        var id = Interlocked.Increment(ref _last).ToString(System.Globalization.CultureInfo.InvariantCulture);
        _waiting[id] = json => Complete(asked, wire, json);
        asked.WhenEnded(() => _waiting.TryRemove(id, out _));
        return $"{_link.Options.Name}/{id}";
    }

    public IReplyTo<TReply> Import<TReply>(string address, IWireValue<TReply> wire)
    {
        return address.Split('/') is [var node, var id]
            ? new RemoteReplyTo<TReply>(address, node, id, wire, _link)
            : throw new FormatException($"Expected a reply address, node/id, but was given '{address}'.");
    }

    /// <summary>Completes an ask, or drops a reply that came after it ended.</summary>
    public void Complete(string id, JsonElement value)
    {
        if (_waiting.TryRemove(id, out var complete))
        {
            complete(value);
        }
        else
        {
            _link.CountDropped("late reply");
        }
    }

    private void Complete<TReply>(TaskReply<TReply> asked, IWireValue<TReply> wire, JsonElement json)
    {
        try
        {
            asked.Complete(wire.Read(new WireReader(json, this)));
        }
#pragma warning disable CA1031 // Whatever is wrong with the reply is the asker's to see.
        catch (Exception error)
#pragma warning restore CA1031
        {
            asked.Fail(error);
        }
    }
}
