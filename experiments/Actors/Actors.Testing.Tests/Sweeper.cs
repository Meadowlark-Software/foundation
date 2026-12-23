namespace Meadowlark.Foundation.Actors.Testing.Tests;

/// <summary>Puts what was poured into a jar.</summary>
internal sealed partial class Sweeper : IActor<SweeperMessage>, IStateful<SweeperState>, IReaction<SpoutEvent, string>
{
    private readonly IActorNode _node;

    public Sweeper(IActorNode node)
    {
        _node = node;
    }

    public SweeperState State { get; private set; } = new(0);

    public static IEnumerable<string> KeysOf(SpoutEvent given) => given switch { Poured poured => [poured.From] };

    private void Handle(SpoutEvent given, IActorContext<SweeperMessage> context)
    {
        if (given is Poured poured)
        {
            State = new SweeperState(State.Swept + poured.Coins);
            context.Send(_node.Get(JarMessage.Kind, new JarId("swept")), new Put(poured.Coins));
        }
    }
}
