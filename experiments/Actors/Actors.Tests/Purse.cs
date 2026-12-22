namespace Meadowlark.Foundation.Actors.Tests;

internal sealed partial class Purse : IActor<PurseMessage>, IStateful<PurseState>
{
    public PurseState State { get; private set; } = new(0, null);

    private void Handle(Put put) => State = State with { Coins = State.Coins + put.Coins };

    private void Handle(Take take)
    {
        State = State with { Coins = State.Coins - take.Coins };
        take.ReplyTo.Reply(State.Coins);
        if (take.ThenFail)
        {
            throw new InvalidOperationException("Failed after replying.");
        }
    }

    private void Handle(Look look) => look.ReplyTo.Reply(State.Coins);

    private static void Handle(SpawnThenFail spawn, IActorContext<PurseMessage> context)
    {
        spawn.Spawned.SetResult(context.Spawn("counter", () => new Counter(new EventLog())));
        throw new InvalidOperationException("Failed after spawning.");
    }
}
