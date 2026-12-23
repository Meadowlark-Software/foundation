namespace Meadowlark.Foundation.Actors.Testing.Tests;

/// <summary>Keeps and publishes what was sold.</summary>
internal sealed partial class Till : ISavedActor<TillMessage, TillState>, IPublisher<TillEvent>
{
    public TillState State { get; private set; } = new([], IsOpen: true);

    private void Handle(Sell sell, ISavedContext<TillMessage> context)
    {
        State = State with { Sales = [.. State.Sales, sell.Sale] };
        context.Publish(new Sold(sell.Sale));
    }

    private TillState Handle(GetSales question) => State;
}
