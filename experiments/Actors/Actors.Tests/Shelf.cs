namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>What carts are emptied onto.</summary>
internal sealed partial class Shelf : IActor<ShelfMessage>, IStateful<CartState>
{
    public CartState State { get; private set; } = new(0);

    private void Handle(PutIn put) => State = new CartState(State.Count + put.Count);
}
