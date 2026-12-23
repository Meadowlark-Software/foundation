namespace Meadowlark.Foundation.Actors;

/// <summary>As <see cref="IWireReply"/>, for a reply of one type.</summary>
internal sealed class WireReply<TReply> : IWireReply
{
    public WireReply(IWireValue<TReply> wire)
    {
        Wire = wire;
    }

    public IWireValue<TReply> Wire { get; }

    public string? Export(object replyTo, NodeReplies replies) => replies.Export((IReplyTo<TReply>)replyTo, Wire);

    public object Import(string address, NodeReplies replies) => replies.Import(address, Wire);

    public object Follow(object replyTo, KnownReply known, TimeProvider time) => new FollowReplyTo<TReply>((ReplyChannel<TReply>)replyTo, Wire, known.Hash, known.Until(time));

    public ISavedReplyTo KeepWith(Delivery delivery) => new SavedReplyTo<TReply>(delivery, Wire);
}
