namespace Meadowlark.Foundation.Actors.Tests;

public union FaultyMessage(Add);

/// <summary>Fails as it starts.</summary>
internal sealed partial class Faulty : IActor<FaultyMessage>
{
    private readonly Action _starting;

    public Faulty(Action starting)
    {
        _starting = starting;
    }

    public ValueTask OnSignal(Signal signal, IActorContext<FaultyMessage> context)
    {
        if (signal is Signal.Stopping)
        {
            return ValueTask.CompletedTask;
        }

        _starting();
        throw new InvalidOperationException("It cannot start.");
    }

    private static int Handle(Add add) => add.Count;
}
