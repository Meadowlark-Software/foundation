using Meadowlark.Foundation.Actors.Testing;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Groceries.Tests;

public sealed class GroceryTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UnixEpoch.AddYears(60));
    private readonly ActorTest _test;

    public GroceryTests()
    {
        _test = new ActorTest(_time);
        _test.Serve(GroceryMessage.Kind, (_, _) => new GroceryList());
        _test.Serve(WeekMessage.Kind, (node, _) => new Week(node));
        _test.Serve(CookbookMessage.Kind, (_, _) => new Cookbook());
        _test.Serve(HabitsMessage.Kind, TripEvent.Stream, (_, _) => new Habits());
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private IActorRef<GroceryMessage> List => _test.Get(GroceryMessage.Kind, HouseholdId.Home);

    private IActorRef<WeekMessage> Week => _test.Get(WeekMessage.Kind, new WeekId("2026-12-21"));

    public ValueTask DisposeAsync() => _test.DisposeAsync();

    [Fact]
    public async Task WhatADinnerNeedsIsOnTheListUntilItIsOffThePlan()
    {
        await AddAsync("2 onions", "Dan");
        await PlanAsync(DayOfWeek.Monday, "Tacos", "1 onion", "1 lb ground beef");
        await PlanAsync(DayOfWeek.Tuesday, "Soup", "3 onions", "carrots");

        Assert.Equal(["carrots: for Soup", "ground beef: 1 lb for Tacos", "onions: 2 for Dan, 1 for Tacos, 3 for Soup"], await ListAsync());

        (await Week.UnplanAsync(DayOfWeek.Monday, Cancellation)).Require();
        Assert.Equal(["carrots: for Soup", "onions: 2 for Dan, 3 for Soup"], await ListAsync());

        // Another dinner on the day takes the place of the first.
        await PlanAsync(DayOfWeek.Tuesday, "Leftovers");
        Assert.Equal(["onions: 2 for Dan"], await ListAsync());
    }

    [Fact]
    public async Task ADinnerThatMovesOrIsPlannedAgainTheSameTakesNothingOutOfTheCart()
    {
        await PlanAsync(DayOfWeek.Monday, "Tacos", "1 onion", "beans");
        await PlanAsync(DayOfWeek.Friday, "Soup", "carrots");
        await ListAsync();
        await TickAsync("onion");
        var tacos = Assert.Single((await WeekAsync()).Dinners, each => each.Title == "Tacos");

        // Said twice, as by a phone that did not hear the answer.
        (await Week.MoveAsync(tacos.Id, DayOfWeek.Friday, Cancellation)).Require();
        (await Week.MoveAsync(tacos.Id, DayOfWeek.Friday, Cancellation)).Require();
        await PlanAsync(DayOfWeek.Friday, "Tacos", "1 onion", "beans", "limes");

        Assert.Equal([(DayOfWeek.Monday, "Soup"), (DayOfWeek.Friday, "Tacos")], (await WeekAsync()).Dinners.Select(each => (each.Day, each.Title)).Order());
        Assert.Equal(["beans: for Tacos", "carrots: for Soup", "limes: for Tacos", "onion: 1 for Tacos (Dan has it)"], await ListAsync());
    }

    [Fact]
    public async Task WhatIsInTheCartIsNeededAgainForMore()
    {
        await PlanAsync(DayOfWeek.Monday, "Tacos", "1 onion");
        await ListAsync();
        await TickAsync("onion");

        await PlanAsync(DayOfWeek.Tuesday, "Soup", "3 onions");

        Assert.Equal(["onion: 3 for Soup"], await ListAsync());
    }

    [Fact]
    public async Task WhatIsInTheCartStaysThoughItsDinnerIsOffThePlan()
    {
        await PlanAsync(DayOfWeek.Monday, "Tacos", "1 onion", "beans");
        await ListAsync();
        await TickAsync("onion");

        (await Week.UnplanAsync(DayOfWeek.Monday, Cancellation)).Require();

        Assert.Equal(["onion: 1 for Tacos (Dan has it)"], await ListAsync());
    }

    [Fact]
    public async Task AMealThatNamesAThingTwiceNeedsBoth()
    {
        await PlanAsync(DayOfWeek.Monday, "Pie", "1 cup butter", "2 eggs", "2 tbsp butter");

        Assert.Equal(["butter: 1 cup + 2 tbsp for Pie", "eggs: 2 for Pie"], await ListAsync());
    }

    [Fact]
    public async Task AThingAddedTwiceIsOnTheListOnceWithTheLastAmountThatWasSaid()
    {
        await AddAsync("2 onions", "Dan");
        await AddAsync("4 Onions", "Sam");
        await AddAsync("onion", "Dan");

        Assert.Equal(["onions: 4 for Dan"], await ListAsync());
    }

    [Fact]
    public async Task AThingCanBeTickedUntickedAndRemoved()
    {
        await AddAsync("milk", "Dan");
        await AddAsync("bread", "Dan");
        await TickAsync("milk");
        Assert.Equal(["bread: for Dan", "milk: for Dan (Dan has it)"], await ListAsync());

        (await List.TickAsync("milk", false, "Sam", Cancellation)).Require();
        (await List.RemoveAsync("bread", Cancellation)).Require();

        Assert.Equal(["milk: for Dan"], await ListAsync());
    }

    [Fact]
    public async Task WhereAThingIsIsRememberedFromTripToTrip()
    {
        await AddAsync("eggplant", "Dan");
        (await List.ShelveAsync("eggplant", Section.Produce, Cancellation)).Require();
        await TickAsync("eggplant");
        (await List.FinishTripAsync(Cancellation)).Require();

        await AddAsync("eggplants", "Dan");

        Assert.Equal(Section.Produce, Assert.Single((await ViewAsync()).Items).Section);
    }

    [Fact]
    public async Task ATripTakesWhatWasBoughtOffTheListAndIsCountedOnce()
    {
        await AddAsync("milk", "Dan");
        await AddAsync("bread", "Dan");
        await TickAsync("milk");
        (await List.FinishTripAsync(Cancellation)).Require();
        (await List.FinishTripAsync(Cancellation)).Require();
        Assert.Equal(["bread: for Dan"], await ListAsync());

        _time.Advance(TimeSpan.FromDays(7));
        await AddAsync("Milk", "Sam");
        await TickAsync("milk");
        await TickAsync("bread");
        (await List.FinishTripAsync(Cancellation)).Require();
        await _test.SettleAsync(Cancellation);

        var habits = (await _test.Get(HabitsMessage.Kind, HouseholdId.Home).GetHabitsAsync(Cancellation)).Require().Habits;
        var last = DateTimeOffset.UnixEpoch.AddYears(60).AddDays(7);
        Assert.Equal([new Habit("bread", 1, last), new Habit("Milk", 2, last)], habits.OrderBy(each => each.Name, StringComparer.Ordinal).Reverse().OrderBy(each => each.Trips));
    }

    [Fact]
    public async Task OneWhoWaitsIsToldOfTheNextChangeAndOneWhoIsBehindAtOnce()
    {
        var seen = (await List.WhenGroceriesChangeAsync(-1, Cancellation)).Require();
        var next = List.WhenGroceriesChangeAsync(seen.Version, Cancellation).AsTask();
        await _test.SettleAsync(Cancellation);
        Assert.False(next.IsCompleted);

        await AddAsync("milk", "Dan");

        Assert.Equal("milk", Assert.Single((await next).Require().Items).Name);
        Assert.NotEqual(seen.Version, (await List.WhenGroceriesChangeAsync(seen.Version, Cancellation)).Require().Version);
    }

    [Fact]
    public async Task ThoseWhoWaitedLongestAreToldWhenThereAreTooMany()
    {
        var seen = (await List.WhenGroceriesChangeAsync(-1, Cancellation)).Require().Version;
        var first = List.WhenGroceriesChangeAsync(seen, Cancellation).AsTask();
        await _test.SettleAsync(Cancellation);

        var others = Enumerable.Range(0, 20).Select(_ => List.WhenGroceriesChangeAsync(seen, Cancellation).AsTask()).ToList();

        Assert.Equal(seen, (await first).Require().Version);
        await _test.SettleAsync(Cancellation);
        Assert.DoesNotContain(others, each => each.IsCompleted);
    }

    [Fact]
    public async Task AMealIsKeptChangedAndForgotten()
    {
        var cookbook = _test.Get(CookbookMessage.Kind, HouseholdId.Home);
        var tacos = new Meal(new MealId(Guid.NewGuid()), "Tacos", [new Line("beans", null)]);
        (await cookbook.SaveMealAsync(tacos, Cancellation)).Require();
        (await cookbook.SaveMealAsync(tacos with { Name = "Bean tacos" }, Cancellation)).Require();

        Assert.Equal("Bean tacos", Assert.Single((await cookbook.WhenCookbookChangesAsync(-1, Cancellation)).Require().Meals).Name);

        Assert.Empty((await cookbook.ForgetMealAsync(tacos.Id, Cancellation)).Require().Meals);
    }

    private async Task AddAsync(string text, string by) => (await List.AddAsync(Line.Parse(text)!, by, Cancellation)).Require(); // Not null, as each test names a thing.

    private async Task TickAsync(string name) => (await List.TickAsync(name, true, "Dan", Cancellation)).Require();

    private async Task PlanAsync(DayOfWeek day, string title, params string[] lines) =>
        (await Week.PlanAsync(day, title, [.. lines.Select(Line.Parse).OfType<Line>()], Cancellation)).Require();

    private async Task<WeekView> WeekAsync() => (await Week.WhenWeekChangesAsync(-1, Cancellation)).Require();

    private async Task<GroceryView> ViewAsync()
    {
        await _test.SettleAsync(Cancellation);
        return (await List.WhenGroceriesChangeAsync(-1, Cancellation)).Require();
    }

    private async Task<IEnumerable<string>> ListAsync() => (await ViewAsync()).Items.OrderBy(each => each.Name, StringComparer.Ordinal).Select(item =>
        $"{item.Name}: {string.Join(", ", item.Reasons.Select(each => $"{each.Amount} for {each.For}".TrimStart()))}{(item.BoughtBy is { } by ? $" ({by} has it)" : string.Empty)}");
}
