namespace Meadowlark.Foundation.Actors;

/// <summary>The reply channel of an ask made on another node.</summary>
internal sealed class RemoteReplyTo<TReply> : ReplyChannel<TReply>
{
    private readonly string _node;
    private readonly string _id;
    private readonly IWireValue<TReply> _wire;
    private readonly NodeLink _link;

    public RemoteReplyTo(string address, string node, string id, IWireValue<TReply> wire, NodeLink link)
    {
        Address = address;
        _node = node;
        _id = id;
        _wire = wire;
        _link = link;
    }

    public string Address { get; }

    protected internal override ReplyChannel<TReply> Copy() => new RemoteReplyTo<TReply>(Address, _node, _id, _wire, _link);

    protected internal override void Send(TReply reply) => _link.Send(_node, WireFrame.Write(json =>
    {
        json.WriteString(WireFrame.Reply, _id);
        new WireWriter(json).Field(WireFrame.Value, reply, _wire);
    }));

    protected internal override void SendRefusal(WireAnswer why) => _link.Send(_node, WireFrame.Write(json =>
    {
        json.WriteString(WireFrame.Reply, _id);
        json.WriteString(WireFrame.Answer, why.ToString());
    }));
}
