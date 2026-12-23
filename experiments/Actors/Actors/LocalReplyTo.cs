namespace Meadowlark.Foundation.Actors;

/// <summary>The reply channel of an ask made in this process.</summary>
internal sealed class LocalReplyTo<TReply> : ReplyChannel<TReply>
{
    public LocalReplyTo(PendingAsk<TReply> ask)
    {
        Ask = ask;
    }

    public PendingAsk<TReply> Ask { get; }

    protected override ReplyChannel<TReply> Copy() => new LocalReplyTo<TReply>(Ask);

    protected override void Send(TReply reply) => Ask.Complete(reply);

    protected override void SendRefusal(WireAnswer why) => Ask.Refuse(why);
}
