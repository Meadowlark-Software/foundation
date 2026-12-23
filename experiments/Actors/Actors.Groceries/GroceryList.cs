namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Represents what a household is to buy, whether for a dinner or as someone wrote it down.</summary>
internal sealed partial class GroceryList : IActor<GroceryMessage>, IStateful<GroceryState>, IPublisher<TripEvent>
{
    public GroceryState State { get; private set; } = new(Version: 0, Items: [], Shelved: [], Waiting: []);

    private GroceryView View => new(State.Version, State.Items);

    private void Handle(WhenGroceriesChange request, Asker<GroceryView> asker, IActorContext<GroceryMessage> context)
    {
        if (request.Seen != State.Version)
        {
            context.Reply(asker, View);
            return;
        }

        State = State with { Waiting = Waiters.With(State.Waiting, asker, View, context) };
    }

    private GroceryView Handle(Add add, IActorContext<GroceryMessage> context) =>
        Change(Put(State.Items, add.Line, new Reason(null, add.By, add.Line.Amount)), context);

    private GroceryView Handle(Tick tick, IActorContext<GroceryMessage> context) =>
        Change([.. State.Items.Select(each => Line.IsSame(each.Name, tick.Name) ? each with { BoughtBy = tick.IsBought ? tick.By : null } : each)], context);

    private GroceryView Handle(Remove remove, IActorContext<GroceryMessage> context) =>
        Change([.. State.Items.Where(each => !Line.IsSame(each.Name, remove.Name))], context);

    private GroceryView Handle(Shelve shelve, IActorContext<GroceryMessage> context)
    {
        State = State with { Shelved = [.. State.Shelved.Where(each => !Line.IsSame(each.Name, shelve.Name)), new Shelved(shelve.Name, shelve.Section)] };
        return Change([.. State.Items.Select(each => Line.IsSame(each.Name, shelve.Name) ? each with { Section = shelve.Section } : each)], context);
    }

    private GroceryView Handle(FinishTrip finish, IActorContext<GroceryMessage> context)
    {
        // Said twice, there is nothing in the cart the second time, and no other trip.
        var bought = State.Items.Where(each => each.BoughtBy is not null).Select(each => each.Name).ToList();
        if (bought.Count == 0)
        {
            return View;
        }

        context.Publish(new TripFinished(bought));
        return Change([.. State.Items.Where(each => each.BoughtBy is null)], context);
    }

    private void Handle(Need need, IActorContext<GroceryMessage> context)
    {
        // A meal may name a thing twice.
        var lines = need.Lines.Aggregate(new List<Line>(), (sum, line) =>
        {
            var at = sum.FindIndex(each => Line.IsSame(each.Name, line.Name));
            if (at < 0)
            {
                sum.Add(line);
            }
            else
            {
                sum[at] = sum[at] with { Amount = Join(sum[at].Amount, line.Amount) };
            }

            return sum;
        });

        var items = new List<Item>();
        foreach (var item in State.Items)
        {
            var before = item.Reasons.FirstOrDefault(each => each.Dinner == need.Dinner);
            if (item.BoughtBy is not null)
            {
                // It is in the cart, whatever became of the dinner, and enough if the dinner needs no other amount.
                items.Add(item);
                lines.RemoveAll(line => before is not null && Line.IsSame(line.Name, item.Name) && line.Amount == before.Amount);
            }
            else if (item.Reasons.Where(each => each.Dinner != need.Dinner).ToList() is { Count: > 0 } others)
            {
                items.Add(item with { Reasons = others });
            }
        }

        Change(lines.Aggregate((IReadOnlyList<Item>)items, (sum, line) => Put(sum, line, new Reason(need.Dinner, need.Title, line.Amount))), context);
    }

    private GroceryView Change(IReadOnlyList<Item> items, IActorContext<GroceryMessage> context)
    {
        var waiting = State.Waiting;
        State = State with { Version = State.Version + 1, Items = items, Waiting = [] };
        Waiters.Tell(waiting, View, context);
        return View;
    }

    private IReadOnlyList<Item> Put(IReadOnlyList<Item> items, Line line, Reason reason)
    {
        if (items.FirstOrDefault(each => Line.IsSame(each.Name, line.Name)) is not { } known)
        {
            var section = State.Shelved.FirstOrDefault(each => Line.IsSame(each.Name, line.Name))?.Section ?? Sections.Guess(line.Name);
            return [.. items, new Item(Name: line.Name, Section: section, Reasons: [reason], BoughtBy: null)];
        }

        // What was in the cart is for what it was needed for before.
        var others = known.BoughtBy is null ? known.Reasons : [];
        var byHand = reason.Dinner is null ? others.FirstOrDefault(each => each.Dinner is null) : null;
        var merged = known with
        {
            BoughtBy = null,
            Reasons = [.. others.Where(each => each != byHand), reason with { Amount = reason.Amount ?? byHand?.Amount }],
        };
        return [.. items.Select(each => each == known ? merged : each)];
    }

    private static string? Join(string? one, string? other) => one is null || other is null ? one ?? other : $"{one} + {other}";
}
