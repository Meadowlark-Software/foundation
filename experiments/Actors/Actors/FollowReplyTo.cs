namespace Meadowlark.Foundation.Actors;

/// <summary>The reply channel of one who follows an actor, which tells them only a reply that they do not have.</summary>
internal sealed class FollowReplyTo<TReply> : ReplyChannel<TReply>, IFollowReplyTo
{
    private readonly IWireValue<TReply> _wire;
    private readonly string _known;

    /// <param name="asker">The way to the asker.</param>
    /// <param name="wire">How the reply is written.</param>
    /// <param name="known">The hash of the reply they have.</param>
    /// <param name="until">As <see cref="Until"/>.</param>
    public FollowReplyTo(ReplyChannel<TReply> asker, IWireValue<TReply> wire, string known, long until)
    {
        Asker = asker;
        _wire = wire;
        _known = known;
        Until = until;
    }

    public ReplyChannel<TReply> Asker { get; }

    public long Until { get; }

    public Action? Same { get; set; }

    public object Again() => new FollowReplyTo<TReply>(Asker, _wire, _known, Until);

    protected internal override ReplyChannel<TReply> Copy() => new FollowReplyTo<TReply>(Asker, _wire, _known, Until) { Same = Same };

    protected internal override void Send(TReply reply)
    {
        if (Same is { } same && KnownReply.HashOf(reply, _wire) == _known)
        {
            same();
        }
        else
        {
            Asker.Send(reply);
        }
    }

    protected internal override void SendRefusal(WireAnswer why) => Asker.SendRefusal(why);
}
