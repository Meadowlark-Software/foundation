namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>A count that can go back to what it started as.</summary>
internal sealed partial class Cart : IActor<CartMessage>, IStateful<CartState>
{
    private readonly IActorNode _node;

    public Cart(IActorNode node)
    {
        _node = node;
    }

    public CartState State { get; private set; } = new(0);

    private void Handle(PutIn put) => State = new CartState(State.Count + put.Count);

    private void Handle(MoveTo move, IActorContext<CartMessage> context)
    {
        if (move.Cart == "shelf")
        {
            context.Send(_node.Get(ShelfMessage.Kind, move.Cart), new PutIn(State.Count));
        }
        else
        {
            context.Send(_node.Get(CartMessage.Kind, move.Cart), new PutIn(State.Count));
        }

        State = new CartState(0);
    }

    private int Handle(Count count) => State.Count;
}
