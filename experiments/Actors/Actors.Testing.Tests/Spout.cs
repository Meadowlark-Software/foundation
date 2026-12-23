namespace Meadowlark.Foundation.Actors.Testing.Tests;

/// <summary>Counts and publishes what is poured from it.</summary>
internal sealed partial class Spout : IActor<SpoutMessage>, IStateful<SpoutState>
{
    private readonly string _name;

    public Spout(string name)
    {
        _name = name;
    }

    public SpoutState State { get; private set; } = new(0);

    private void Handle(PourOut pour, IActorContext<SpoutMessage> context)
    {
        State = new SpoutState(State.Coins + pour.Coins);
        context.Publish(SpoutEvent.Stream, _name, new Poured(_name, pour.Coins));
    }
}
