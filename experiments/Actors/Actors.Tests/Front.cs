namespace Meadowlark.Foundation.Actors.Tests;

public sealed record CountFor : IRequest<int>;

public sealed record CountOrElse : IRequest<int>;

public sealed record FrontState(int Refused);

public union FrontMessage(CountFor, CountOrElse);

/// <summary>Has a counter answer for it, or answers itself if that one will not.</summary>
internal sealed partial class Front : IActor<FrontMessage>, IStateful<FrontState>
{
    private readonly IActorRef<CounterMessage> _counter;

    public Front(IActorRef<CounterMessage> counter)
    {
        _counter = counter;
    }

    public FrontState State { get; private set; } = new(0);

    private void Handle(CountFor request, IReplyTo<int> replyTo) => _counter.ForwardGetCount(replyTo);

    private void Handle(CountOrElse request, IReplyTo<int> replyTo)
    {
        if (_counter.ForwardGetCount(replyTo) is not TellOutcome.Accepted)
        {
            State = new FrontState(State.Refused + 1);
            replyTo.Reply(-State.Refused);
        }
    }
}
