namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Represents what a household is to buy, whether for a dinner or as someone wrote it down.</summary>
internal sealed partial class GroceryList : ISavedActor<GroceryMessage, GroceryState>, IPublisher<TripEvent>
{
    public GroceryState State { get; private set; } = new(Items: [], Shelved: []);

    private void Handle(Add add) => Change(Put(State.Items, add.Line, new Reason(null, add.By, add.Line.Amount)));

    private void Handle(Tick tick) =>
        Change([.. State.Items.Select(each => Line.IsSame(each.Name, tick.Name) ? each with { BoughtBy = tick.IsBought ? tick.By : null } : each)]);

    private void Handle(Remove remove) => Change([.. State.Items.Where(each => !Line.IsSame(each.Name, remove.Name))]);

    private void Handle(Shelve shelve) => State = new GroceryState(
        Items: [.. State.Items.Select(each => Line.IsSame(each.Name, shelve.Name) ? each with { Section = shelve.Section } : each)],
        Shelved: [.. State.Shelved.Where(each => !Line.IsSame(each.Name, shelve.Name)), new Shelved(shelve.Name, shelve.Section)]);

    private void Handle(FinishTrip finish, ISavedContext<GroceryMessage> context)
    {
        // Said twice, there is nothing in the cart the second time, and no other trip.
        var bought = State.Items
            .Where(each => each.BoughtBy is not null)
            .Select(each => new Purchase(Name: each.Name, Amounts: [.. each.Reasons.Select(reason => reason.Amount).OfType<string>()], By: each.BoughtBy!)) // Not null, as these are in a cart.
            .ToList();
        if (bought.Count > 0)
        {
            context.Publish(new TripFinished(bought));
            Change([.. State.Items.Where(each => each.BoughtBy is null)]);
        }
    }

    private GroceryView Handle(GetGroceries question) => new(State.Items);

    private void Handle(Need need)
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

        Change(lines.Aggregate((IReadOnlyList<Item>)items, (sum, line) => Put(sum, line, new Reason(need.Dinner, need.Title, line.Amount))));
    }

    private void Change(IReadOnlyList<Item> items) => State = State with { Items = items };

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
