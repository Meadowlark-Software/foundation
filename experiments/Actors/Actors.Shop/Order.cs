namespace Meadowlark.Foundation.Actors.Shop;

/// <summary>Takes one order from its stock to its payment, and undoes what was done if either fails.</summary>
internal sealed partial class Order : IActor<OrderMessage>, IStateful<OrderState>
{
    private readonly IActorNode _node;
    private readonly OrderId _id;

    public Order(IActorNode node, OrderId id)
    {
        _node = node;
        _id = id;
    }

    public OrderState State { get; private set; } = new(Phase: Phase.New, Lines: [], Total: 0m, Reserved: [], Note: null);

    private OrderState Handle(GetOrder request) => State;

    private OrderState Handle(Place place, IActorContext<OrderMessage> context)
    {
        if (State.Phase != Phase.New)
        {
            return State;
        }

        if (place.Lines.Count == 0 || place.Lines.Any(line => line.Quantity < 1))
        {
            State = State with { Phase = Phase.Cancelled, Note = "An order needs lines, each of one or more." };
            return State;
        }

        State = State with { Phase = Phase.Reserving, Lines = place.Lines, Total = place.Total };
        foreach (var line in State.Lines)
        {
            context.Send(_node.Get(StockMessage.Kind, line.Sku), new Reserve(_id, line.Quantity));
        }

        return State;
    }

    private void HandleReply(Reserve reserve, bool isReserved, Sku sku, IActorContext<OrderMessage> context)
    {
        // After a refusal there is nothing to do: the release sent then follows each reservation.
        if (State.Phase != Phase.Reserving)
        {
            return;
        }

        if (!isReserved)
        {
            Cancel($"There is not enough of '{sku.Code}'.", context);
            return;
        }

        State = State with { Reserved = [.. State.Reserved, sku] };
        if (State.Reserved.Count == State.Lines.Count)
        {
            State = State with { Phase = Phase.Paying };
            context.Send(_node.Get(PaymentMessage.Kind, _id), new Charge(State.Total));
        }
    }

    private void HandleReply(Charge charge, PaymentResult result, IActorContext<OrderMessage> context)
    {
        switch (result)
        {
            case Paid paid:
                State = State with { Phase = Phase.Confirmed, Note = paid.Receipt };
                foreach (var line in State.Lines)
                {
                    context.Send(_node.Get(StockMessage.Kind, line.Sku), new Ship(_id));
                }

                break;
            case Declined declined:
                Cancel(declined.Why, context);
                break;
        }
    }

    private void Cancel(string why, IActorContext<OrderMessage> context)
    {
        State = State with { Phase = Phase.Cancelled, Note = why };
        foreach (var line in State.Lines)
        {
            context.Send(_node.Get(StockMessage.Kind, line.Sku), new Release(_id));
        }
    }
}
