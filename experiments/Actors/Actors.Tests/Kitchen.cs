namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Keeps who asked for each dish, and replies to them while handling a later message.</summary>
internal sealed partial class Kitchen : IActor<KitchenMessage>, IStateful<KitchenState>
{
    private readonly Action<CommandId?> _cooking;

    /// <param name="cooking">Run by each order's handler, last, with which message that is.</param>
    public Kitchen(Action<CommandId?> cooking)
    {
        _cooking = cooking;
    }

    public KitchenState State { get; private set; } = new([], 0);

    private void Handle(Cook cook, Asker<string> asker, IActorContext<KitchenMessage> context)
    {
        switch (cook.Dish)
        {
            case "air":
                return;
            case "water":
                context.Reply(asker, "water at once");
                return;
        }

        State = State with { Orders = [.. State.Orders, new KitchenOrder(cook.Dish, asker)] };
        _cooking(context.Command);
    }

    private void Handle(Serve serve, IActorContext<KitchenMessage> context)
    {
        var served = State.Served;
        foreach (var order in State.Orders)
        {
            context.Reply(order.Asker, $"{order.Dish} #{++served}");
        }

        State = new KitchenState([], served);
    }
}
