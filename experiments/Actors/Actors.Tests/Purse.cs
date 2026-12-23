namespace Meadowlark.Foundation.Actors.Tests;

internal sealed partial class Purse : IActor<PurseMessage>, IStateful<PurseState>
{
    public PurseState State { get; private set; } = new(0, null);

    private void Handle(Put put) => State = State with { Coins = State.Coins + put.Coins };

    private void Handle(Take take, IReplyTo<int> replyTo)
    {
        State = State with { Coins = State.Coins - take.Coins };
        replyTo.Reply(State.Coins);
        if (take.ThenFail)
        {
            throw new InvalidOperationException("Failed after replying.");
        }
    }

    private int Handle(Look look) => State.Coins;

    private static void Handle(SpawnThenFail spawn, IActorContext<PurseMessage> context)
    {
        spawn.Spawned.SetResult(context.Spawn("counter", () => new Counter(new EventLog())));
        throw new InvalidOperationException("Failed after spawning.");
    }
}
