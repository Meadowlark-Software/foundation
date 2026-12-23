namespace Meadowlark.Foundation.Actors.Tests;

public sealed record CountFor : IRequest<int>;

public sealed record CountOrElse : IRequest<int>;

public sealed record CountThenFail : IRequest<int>;

public union FrontMessage(CountFor, CountOrElse, CountThenFail);

/// <summary>Has a counter answer for it, or answers itself if that one will not.</summary>
internal sealed partial class Front : IActor<FrontMessage>
{
    private readonly IActorRef<CounterMessage> _counter;
    private int _refused;

    public Front(IActorRef<CounterMessage> counter)
    {
        _counter = counter;
    }

    private void Handle(CountFor request, IReplyTo<int> replyTo) => _counter.ForwardGetCount(replyTo);

    private void Handle(CountOrElse request, IReplyTo<int> replyTo)
    {
        if (_counter.ForwardGetCount(replyTo) is not TellOutcome.Accepted)
        {
            replyTo.Reply(-++_refused);
        }
    }

    private void Handle(CountThenFail request, IReplyTo<int> replyTo)
    {
        _counter.ForwardGetCount(replyTo);
        throw new InvalidOperationException("Failed after passing the request on.");
    }
}
