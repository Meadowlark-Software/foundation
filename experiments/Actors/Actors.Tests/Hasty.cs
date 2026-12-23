namespace Meadowlark.Foundation.Actors.Tests;

public union HastyMessage(Increment, Fail);

/// <summary>Has its work fail, and fails as it stops.</summary>
internal sealed partial class Hasty : IActor<HastyMessage>
{
    public ValueTask OnSignal(Signal signal, IActorContext<HastyMessage> context) =>
        signal is Signal.Stopping ? throw new NotSupportedException("It cannot stop.") : ValueTask.CompletedTask;

    private static void Handle(Increment increment, IActorContext<HastyMessage> context) =>
        context.Run(static _ => Task.FromException<int>(new TimeZoneNotFoundException()), static _ => new Fail("Never told."));

    private static void Handle(Fail fail)
    {
    }
}
