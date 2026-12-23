namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Sends for dishes, and keeps the meals.</summary>
internal sealed partial class Diner : ISavedActor<DinerMessage, DinerState>
{
    public DinerState State { get; private set; } = new([]);

    private static void Handle(Dine dine, ISavedContext<DinerMessage> context) => context.To(KitchenMessage.Kind, "k").Cook(dine.Dish);

    private void HandleReply(Cook cook, string meal) => State = new DinerState([.. State.Meals, $"{cook.Dish}: {meal}"]);

    private IReadOnlyList<string> Handle(GetMeals request) => State.Meals;
}
