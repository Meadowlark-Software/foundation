namespace Meadowlark.Foundation.Actors;

/// <summary>The reply channel of a request sent with <c>Send</c>: the reply is saved with what the handler did, and goes with the answer.</summary>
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

    public void Reply(TReply reply)
    {
        if (_delivery.Reply is not null)
        {
            throw new InvalidOperationException("A request can be replied to once, but was replied to again.");
        }

        _delivery.Reply = WireFrame.WriteValue(json => _wire.Write(new WireWriter(json), reply));
    }
}
