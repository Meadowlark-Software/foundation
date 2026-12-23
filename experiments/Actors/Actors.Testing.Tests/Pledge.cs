namespace Meadowlark.Foundation.Actors.Testing.Tests;

/// <summary>Pays what it promised, when it is reminded to.</summary>
internal sealed partial class Pledge : IActor<PledgeMessage>, IStateful<PledgeState>
{
    private readonly Action _paying;

    public Pledge(Action paying)
    {
        _paying = paying;
    }

    public PledgeState State { get; private set; } = new(0);

    private static void Handle(Promise promise, IActorContext<PledgeMessage> context)
    {
        if (promise.Coins < 0)
        {
            context.CancelReminder(new Pay(-promise.Coins));
        }
        else
        {
            context.Remind(new Pay(promise.Coins), TimeSpan.FromHours(1));
        }
    }

    private void Handle(Pay pay)
    {
        State = new PledgeState(State.Paid + pay.Coins);
        _paying();
    }

    private int Handle(GetPaid request) => State.Paid;
}
