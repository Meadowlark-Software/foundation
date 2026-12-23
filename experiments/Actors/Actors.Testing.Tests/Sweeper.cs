namespace Meadowlark.Foundation.Actors.Testing.Tests;

/// <summary>Puts what was poured into a jar.</summary>
internal sealed partial class Sweeper : ISavedActor<SweeperMessage, SweeperState>, IReaction<SpoutEvent>
{
    public SweeperState State { get; private set; } = new(0);

    public static IEnumerable<string> KeysOf(SpoutEvent given) => given switch { Poured poured => [poured.From] };

    private void Handle(SpoutEvent given, ISavedContext<SweeperMessage> context)
    {
        if (given is Poured poured)
        {
            State = new SweeperState(State.Swept + poured.Coins);
            context.To(JarMessage.Kind, new JarId("swept")).Put(poured.Coins);
        }
    }

    private int Handle(GetSwept request) => State.Swept;
}
