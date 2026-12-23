namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Sends for dishes, and keeps the meals.</summary>
internal sealed partial class Diner : IActor<DinerMessage>, IStateful<DinerState>
{
    private readonly IActorNode _node;

    public Diner(IActorNode node)
    {
        _node = node;
    }

    public DinerState State { get; private set; } = new([]);

    private void Handle(Dine dine, IActorContext<DinerMessage> context) => context.Send(_node.Get(KitchenMessage.Kind, "k"), new Cook(dine.Dish));

    private void HandleReply(Cook cook, string meal) => State = new DinerState([.. State.Meals, $"{cook.Dish}: {meal}"]);

    private IReadOnlyList<string> Handle(GetMeals request) => State.Meals;
}
