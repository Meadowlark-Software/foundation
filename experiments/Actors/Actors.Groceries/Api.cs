using System.Globalization;
using System.Security.Claims;
using Meadowlark.Foundation.Actors.Web;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>What the page asks of the actors.</summary>
/// <remarks>Static: it only maps routes.</remarks>
internal static class Api
{
    private const int LongestName = 80;
    private const int MostLines = 60;

    public static void Map(IEndpointRouteBuilder app, IActors node)
    {
        var list = node.Get(GroceryMessage.Kind, HouseholdId.Home);
        app.MapPost("list/add", async (AddRequest body, ClaimsPrincipal person, CancellationToken stopping) =>
            Line.Parse(body.Text) is { } line ? Answer(await list.AddAsync(line, NameOf(person), stopping)) : Wrong("Say what to buy, in 80 letters or fewer."));
        app.MapPost("list/tick", async (TickRequest body, ClaimsPrincipal person, CancellationToken stopping) =>
            Answer(await list.TickAsync(body.Name, body.IsBought, NameOf(person), stopping)));
        app.MapPost("list/remove", async (RemoveRequest body, CancellationToken stopping) => Answer(await list.RemoveAsync(body.Name, stopping)));
        app.MapPost("list/shelve", async (ShelveRequest body, CancellationToken stopping) =>
            IsName(body.Name) && Enum.IsDefined(body.Section) ? Answer(await list.ShelveAsync(body.Name, body.Section, stopping)) : Wrong("Say what is where."));
        app.MapPut("list/finish", async (CancellationToken stopping) => Answer(await list.FinishTripAsync(stopping)));

        // After the list, so that a trip just finished counts.
        app.MapGet("habits", async (CancellationToken stopping) =>
            await node.Get(HabitsMessage.Kind, HouseholdId.Home).GetHabitsAsync(stopping, after: list) is AskOutcome<HabitsState>.Replied { Value: var habits }
                ? (IResult)TypedResults.Ok(habits)
                : TypedResults.StatusCode(StatusCodes.Status503ServiceUnavailable));

        app.MapPut("weeks/{monday}/{day}", async (string monday, DayOfWeek day, PlanRequest body, CancellationToken stopping) =>
            WeekOf(monday) is { } week && Enum.IsDefined(day) && IsName(body.Title) && LinesOf(body.Lines) is { } lines
                ? Answer(await node.Get(WeekMessage.Kind, week).PlanAsync(day, body.Title.Trim(), lines, stopping))
                : Wrong("Say what to eat, in 80 letters or fewer, on a day of a week that starts on a Monday."));
        app.MapDelete("weeks/{monday}/{day}", async (string monday, DayOfWeek day, CancellationToken stopping) =>
            WeekOf(monday) is { } week && Enum.IsDefined(day) ? Answer(await node.Get(WeekMessage.Kind, week).UnplanAsync(day, stopping)) : Wrong("There is no such day."));
        app.MapPost("weeks/{monday}/move", async (string monday, MoveRequest body, CancellationToken stopping) =>
            WeekOf(monday) is { } week && Enum.IsDefined(body.To)
                ? Answer(await node.Get(WeekMessage.Kind, week).MoveAsync(new DinnerId(body.Dinner), body.To, stopping))
                : Wrong("There is no such day."));

        var cookbook = node.Get(CookbookMessage.Kind, HouseholdId.Home);
        app.MapPut("meals/{id:guid}", async (Guid id, MealRequest body, CancellationToken stopping) =>
            IsName(body.Name) && LinesOf(body.Lines) is { } lines
                ? Answer(await cookbook.SaveMealAsync(new Meal(new MealId(id), body.Name.Trim(), lines), stopping))
                : Wrong("Give the meal a name of 80 letters or fewer, and up to 60 ingredients."));
        app.MapDelete("meals/{id:guid}", async (Guid id, CancellationToken stopping) => Answer(await cookbook.ForgetMealAsync(new MealId(id), stopping)));

        app.MapGet("live/{monday}", (string monday) => WeekOf(monday) is { } week
            ? new LiveUpdates()
                .Add("list", list.FollowGroceries)
                .Add("week", node.Get(WeekMessage.Kind, week).FollowWeek)
                .Add("cookbook", cookbook.FollowCookbook)
            : Wrong("A week is written as the date of its Monday."));
    }

    // Safe to say again, as each says how things should be, and not what to change. The page sees what came of it as it follows the actor.
    private static IResult Answer(DeliveryOutcome outcome) =>
        Results.StatusCode(outcome is DeliveryOutcome.Handled ? StatusCodes.Status204NoContent : StatusCodes.Status503ServiceUnavailable);

    private static IResult Wrong(string why) => Results.Text(why, statusCode: StatusCodes.Status400BadRequest);

    // The session says who it is, so that nobody can write in another's name.
    private static string NameOf(ClaimsPrincipal person) => person.Identity?.Name is { Length: > 0 } name ? name : "Someone";

    private static bool IsName(string text) => text.Trim().Length is > 0 and <= LongestName;

    private static WeekId? WeekOf(string monday) =>
        DateOnly.TryParseExact(monday, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) && date.DayOfWeek == DayOfWeek.Monday
            ? new WeekId(monday)
            : null;

    private static List<Line>? LinesOf(IReadOnlyList<string> texts)
    {
        var written = texts.Where(text => !string.IsNullOrWhiteSpace(text)).ToList();
        var lines = written.Select(Line.Parse).OfType<Line>().ToList();
        return lines.Count == written.Count && lines.Count <= MostLines ? lines : null;
    }
}
