namespace Meadowlark.Foundation.Actors.Testing.Tests;

/// <summary>A cup that is filled only by what a jar replies.</summary>
internal sealed partial class Cup : IActor<CupMessage>, IStateful<CupState>
{
    private readonly IActorNode _node;
    private readonly Action _filling;

    /// <param name="node">Where it finds jars.</param>
    /// <param name="filling">Run by the handler of each reply.</param>
    public Cup(IActorNode node, Action filling)
    {
        _node = node;
        _filling = filling;
    }

    public CupState State { get; private set; } = new(0, 0);

    private void Handle(Draw draw, IActorContext<CupMessage> context) => context.Send(_node.Get(JarMessage.Kind, draw.From), new Take(draw.Coins));

    private void HandleReply(Take take, bool isTaken)
    {
        State = isTaken ? State with { Coins = State.Coins + take.Coins } : State with { Refused = State.Refused + 1 };
        _filling();
    }

    private CupState Handle(Look request) => State;
}
