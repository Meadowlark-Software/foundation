namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Asks for a dish, which is there only once someone says <see cref="Serve"/>. An order for "air" is not written down, and "water" is always there.</summary>
public sealed record Cook(string Dish) : IRequest<string>;

/// <summary>Replies to everyone who waits.</summary>
public sealed record Serve;

[WireProtocol<string>("kitchens")]
public union KitchenMessage(Cook, Serve);

public sealed record KitchenOrder(string Dish, Asker<string> Asker);

public sealed record KitchenState(IReadOnlyList<KitchenOrder> Orders, int Served);

public sealed record Dine(string Dish);

public sealed record GetMeals : IQuestion<IReadOnlyList<string>>;

[WireProtocol<string>("diners")]
public union DinerMessage(Dine, GetMeals);

public sealed record DinerState(IReadOnlyList<string> Meals);
