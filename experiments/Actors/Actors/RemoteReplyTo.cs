namespace Meadowlark.Foundation.Actors;

/// <summary>The reply channel of an ask made on another node.</summary>
internal sealed class RemoteReplyTo<TReply> : IReplyTo<TReply>
{
    private readonly string _node;
    private readonly string _id;
    private readonly IWireValue<TReply> _wire;
    private readonly NodeLink _link;
    private bool _replied;

    public RemoteReplyTo(string address, string node, string id, IWireValue<TReply> wire, NodeLink link)
    {
        Address = address;
        _node = node;
        _id = id;
        _wire = wire;
        _link = link;
    }

    public string Address { get; }

    public void Reply(TReply reply)
    {
        if (Interlocked.Exchange(ref _replied, true))
        {
            throw new InvalidOperationException("A request can be replied to once, but was replied to again.");
        }

        var frame = WireFrame.Write(json =>
        {
            json.WriteString(WireFrame.Reply, _id);
            new WireWriter(json, new NoReplies()).Field(WireFrame.Value, reply, _wire);
        });
        HeldReplies.Send(() => _link.Send(_node, frame));
    }
}
