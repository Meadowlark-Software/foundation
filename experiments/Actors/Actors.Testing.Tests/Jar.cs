namespace Meadowlark.Foundation.Actors.Testing.Tests;

/// <summary>A jar that is right, except for what a test has it do as coins arrive.</summary>
internal sealed partial class Jar : IActor<JarMessage>, IStateful<JarState>
{
    private readonly IActorNode _node;
    private readonly Action<int> _arrived;

    public Jar(IActorNode node, Action<int> arrived)
    {
        _node = node;
        _arrived = arrived;
    }

    public JarState State { get; private set; } = new(0);

    private void Handle(Put put)
    {
        State = new JarState(State.Coins + put.Coins);
        _arrived(put.Coins);
    }

    private static void Handle(PutLater later, IActorContext<JarMessage> context) => context.Run(
        async stopping =>
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), context.Time, stopping);
            return later.Coins;
        },
        coins => new Put(coins));

    private void Handle(Pour pour, IActorContext<JarMessage> context)
    {
        State = new JarState(State.Coins - pour.Coins);
        context.Send(_node.Get(JarMessage.Kind, pour.To), new Put(pour.Coins));
    }

    private bool Handle(Take take)
    {
        _arrived(-take.Coins);
        if (take.Coins > State.Coins)
        {
            return false;
        }

        State = new JarState(State.Coins - take.Coins);
        return true;
    }

    private int Handle(Count request) => State.Coins;

    private void Handle(CountOf request, IReplyTo<int> replyTo) => _node.Get(JarMessage.Kind, request.Other).ForwardCount(replyTo);
}
