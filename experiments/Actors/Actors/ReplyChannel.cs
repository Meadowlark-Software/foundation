namespace Meadowlark.Foundation.Actors;

/// <summary>The reply channel of an ask, as one actor holds it. The asker hears once from it: the reply, or why there is none.</summary>
internal abstract class ReplyChannel<TReply> : IReplyTo<TReply>, IReplyChannel
{
    private bool _replied;
    private bool _answered;
    private bool _passedOn;
    private bool _wasRefused;

    public void Reply(TReply reply)
    {
        if (Interlocked.Exchange(ref _replied, true))
        {
            throw new InvalidOperationException("A request can be replied to once, but was replied to again.");
        }

        HeldReplies.Send(() => Answer(() => Send(reply)), dropped: () => Answer(() => SendRefusal(WireAnswer.Failed)));
    }

    public void Refuse(WireAnswer why)
    {
        if (!Volatile.Read(ref _passedOn))
        {
            Answer(() => SendRefusal(why));
        }
    }

    /// <summary>Tells another actor the request, and once it has it, leaves the asker to that one.</summary>
    public TellOutcome PassOn(Func<object, TellOutcome> tell)
    {
        // A channel of its own, so that what becomes of the request there is told, and what becomes of it here is not.
        var told = tell(Copy());
        if (told is TellOutcome.Accepted)
        {
            Volatile.Write(ref _passedOn, true);
        }
        else
        {
            _wasRefused = true;
        }

        return told;
    }

    public void EndHandler()
    {
        // This does nothing if its handler replied itself instead, or found another to pass it on to.
        if (_wasRefused)
        {
            Refuse(WireAnswer.Stopped);
        }
    }

    /// <summary>Leaves the asker to work that runs beside the actor.</summary>
    /// <returns>The channel for the work.</returns>
    public IReplyTo<TReply> HandOver()
    {
        Volatile.Write(ref _passedOn, true);
        return Copy();
    }

    /// <returns>Another channel to the same asker.</returns>
    protected internal abstract ReplyChannel<TReply> Copy();

    protected internal abstract void Send(TReply reply);

    protected internal abstract void SendRefusal(WireAnswer why);

    private void Answer(Action send)
    {
        if (!Interlocked.Exchange(ref _answered, true))
        {
            send();
        }
    }
}
