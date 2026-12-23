namespace Meadowlark.Foundation.Actors;

/// <summary>The reply channel of a request sent with <c>Send</c>: the reply is saved with what the handler did, and goes with the answer, unless the actor keeps it for later.</summary>
/// <remarks>So it must be given before the handler returns; what is not saved by then could be lost.</remarks>
internal sealed class SavedReplyTo<TReply> : IReplyTo<TReply>, ISavedReplyTo
{
    private readonly Delivery _delivery;
    private readonly IWireValue<TReply> _wire;

    public SavedReplyTo(Delivery delivery, IWireValue<TReply> wire)
    {
        _delivery = delivery;
        _wire = wire;
    }

    /// <summary>Has the sender wait for a reply that comes later.</summary>
    /// <returns>The request to reply to.</returns>
    public CommandId Keep()
    {
        if (_delivery.Reply is not null)
        {
            throw new InvalidOperationException("A request that was replied to has nobody left to keep.");
        }

        _delivery.IsReplyKept = true;
        return _delivery.Command!; // Not null, as only a message that was sent has its reply wanted this way.
    }

    public void Reply(TReply reply)
    {
        if (_delivery.Reply is not null || _delivery.IsReplyKept)
        {
            throw new InvalidOperationException("A request can be replied to once, but was replied to again.");
        }

        _delivery.Reply = WireFrame.WriteValue(json => _wire.Write(new WireWriter(json), reply));
    }
}
