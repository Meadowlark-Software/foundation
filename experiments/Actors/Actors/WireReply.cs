namespace Meadowlark.Foundation.Actors;

/// <summary>As <see cref="IWireReply"/>, for a reply of one type.</summary>
internal sealed class WireReply<TReply> : IWireReply
{
    private readonly IWireValue<TReply> _wire;

    public WireReply(IWireValue<TReply> wire)
    {
        _wire = wire;
    }

    public string? Export(object replyTo, NodeReplies replies) => replies.Export((IReplyTo<TReply>)replyTo, _wire);

    public object Import(string address, NodeReplies replies) => replies.Import(address, _wire);

    public ISavedReplyTo KeepWith(Delivery delivery) => new SavedReplyTo<TReply>(delivery, _wire);
}
