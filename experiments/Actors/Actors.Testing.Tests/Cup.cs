namespace Meadowlark.Foundation.Actors.Testing.Tests;

/// <summary>A cup that is filled only by what a jar replies.</summary>
internal sealed partial class Cup : ISavedActor<CupMessage, CupState>
{
    private readonly Action _filling;

    /// <param name="filling">Run by the handler of each reply.</param>
    public Cup(Action filling)
    {
        _filling = filling;
    }

    public CupState State { get; private set; } = new(0, 0);

    private static void Handle(Draw draw, ISavedContext<CupMessage> context) => context.To(JarMessage.Kind, draw.From).Take(draw.Coins);

    private void HandleReply(Take take, bool isTaken)
    {
        State = isTaken ? State with { Coins = State.Coins + take.Coins } : State with { Refused = State.Refused + 1 };
        _filling();
    }

    private CupState Handle(Look request) => State;
}
