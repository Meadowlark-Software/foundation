namespace Meadowlark.Foundation.Actors.Testing.Tests;

/// <summary>Counts and publishes what is poured from it.</summary>
internal sealed partial class Spout : ISavedActor<SpoutMessage, SpoutState>, IPublisher<SpoutEvent>
{
    private readonly string _name;

    public Spout(string name)
    {
        _name = name;
    }

    public SpoutState State { get; private set; } = new(0);

    private void Handle(PourOut pour, ISavedContext<SpoutMessage> context)
    {
        State = new SpoutState(State.Coins + pour.Coins);
        context.Publish(new Poured(_name, pour.Coins));
    }
}
