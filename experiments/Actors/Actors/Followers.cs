namespace Meadowlark.Foundation.Actors;

/// <summary>Those who follow one actor and have its answer already. Each is answered once it changes, or not at all if that takes too long for them.</summary>
/// <remarks>Used only by the actor's own loop, apart from what is posted to its mailbox.</remarks>
internal sealed class Followers<TMessage>
{
    private readonly List<Envelope<TMessage>.Message> _waiting = [];
    private readonly Mailbox<TMessage> _mailbox;
    private readonly TimeProvider _time;
    private long _change;

    public Followers(Mailbox<TMessage> mailbox, TimeProvider time)
    {
        _mailbox = mailbox;
        _time = time;
    }

    /// <summary>Gets a value indicating whether any of them still waits.</summary>
    public bool IsAny
    {
        get
        {
            Forget();
            return _waiting.Count > 0;
        }
    }

    public static bool IsOne(Envelope<TMessage> envelope) => envelope is Envelope<TMessage>.Message { ReplyTo: IFollowReplyTo };

    /// <summary>Has a question come back, instead of being answered, if its asker has that answer.</summary>
    /// <param name="question">The question, handled next.</param>
    /// <param name="change">How often the actor has changed so far.</param>
    public void Begin(Envelope<TMessage>.Message question, long change)
    {
        if (question.ReplyTo is IFollowReplyTo follower)
        {
            follower.Same = () => Post(new Envelope<TMessage>.SameReply(question with { ReplyTo = follower.Again() }, change));
        }
    }

    /// <summary>Keeps a question whose asker has the answer, or asks it again if the actor changed since it was handled.</summary>
    public void Keep(Envelope<TMessage>.SameReply same, long change)
    {
        if (same.Change != change)
        {
            Post(new Envelope<TMessage>.AskedAgain(same.Question));
            return;
        }

        Forget();
        _waiting.Add(same.Question);
    }

    /// <summary>Asks all of them again if the actor has changed.</summary>
    public void Tell(long change)
    {
        if (change == _change)
        {
            return;
        }

        _change = change;
        Forget();
        foreach (var question in _waiting)
        {
            Post(new Envelope<TMessage>.AskedAgain(question));
        }

        _waiting.Clear();
    }

    /// <summary>Has them ask elsewhere, or start the actor again.</summary>
    public void Refuse()
    {
        foreach (var question in _waiting)
        {
            Refuse(question);
        }

        _waiting.Clear();
    }

    private static void Refuse(Envelope<TMessage>.Message question) => (question.ReplyTo as IReplyChannel)?.Refuse(WireAnswer.Stopped);

    private void Forget()
    {
        var now = _time.GetTimestamp();
        _waiting.RemoveAll(question => question.ReplyTo is IFollowReplyTo follower && follower.Until <= now);
    }

    private void Post(Envelope<TMessage>.FromFollower question)
    {
        if (!_mailbox.Post(question))
        {
            Refuse(question.Question);
        }
    }
}
