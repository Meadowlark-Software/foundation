namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>A count that can go back to what it started as.</summary>
internal sealed partial class Cart : ISavedActor<CartMessage, CartState>
{
    private readonly Action? _putIn;

    public Cart(Action? putIn = null)
    {
        _putIn = putIn;
    }

    public CartState State { get; private set; } = new(0);

    private void Handle(PutIn put)
    {
        _putIn?.Invoke();
        State = new CartState(State.Count + put.Count);
    }

    private void Handle(MoveTo move, ISavedContext<CartMessage> context)
    {
        if (move.Cart == "shelf")
        {
            context.To(ShelfMessage.Kind, move.Cart).PutIn(State.Count);
        }
        else
        {
            context.To(CartMessage.Kind, move.Cart).PutIn(State.Count);
        }

        State = new CartState(0);
    }

    private int Handle(Count count) => State.Count;
}
