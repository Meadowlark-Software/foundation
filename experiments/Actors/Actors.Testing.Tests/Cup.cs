namespace Meadowlark.Foundation.Actors.Testing.Tests;

/// <summary>A cup that is filled only by what a jar replies.</summary>
internal sealed partial class Cup : IActor<CupMessage>, IStateful<CupState>
{
    private readonly IActorNode _node;

    public Cup(IActorNode node)
    {
        _node = node;
    }

    public CupState State { get; private set; } = new(0, 0);

    private void Handle(Draw draw, IActorContext<CupMessage> context) => context.Send(_node.Get(JarMessage.Kind, draw.From), new Take(draw.Coins));

    private void HandleReply(Take take, bool isTaken) =>
        State = isTaken ? State with { Coins = State.Coins + take.Coins } : State with { Refused = State.Refused + 1 };

    private CupState Handle(Look request) => State;
}
