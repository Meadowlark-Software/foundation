using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading.Channels;

namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Follows what one page shows: the list, a week and the cookbook, each as it is now and whenever it changes.</summary>
internal sealed class Live
{
    // Shorter than what lies between may take a silent connection for dead.
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(25);

    private readonly IActorNode _node;
    private readonly TimeProvider _time;
    private readonly CancellationToken _closing;

    /// <param name="node">Reaches the actors.</param>
    /// <param name="time">The clock.</param>
    /// <param name="closing">Cancelled when the app stops, which would otherwise wait for each open page.</param>
    public Live(IActorNode node, TimeProvider time, CancellationToken closing)
    {
        _node = node;
        _time = time;
        _closing = closing;
    }

    public async IAsyncEnumerable<SseItem<string>> FollowAsync(WeekId week, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // Few, as a page that reads slowly needs only the latest.
        var changes = Channel.CreateBounded<SseItem<string>>(8);
        using var ending = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _closing);
        var stopping = ending.Token;
        var list = _node.Get(GroceryMessage.Kind, HouseholdId.Home);
        var plan = _node.Get(WeekMessage.Kind, week);
        var cookbook = _node.Get(CookbookMessage.Kind, HouseholdId.Home);
        var following = Task.WhenAll(
            FollowAsync("list", seen => list.WhenGroceriesChangeAsync(seen, stopping, Wait), view => view.Version, WebJson.Default.GroceryView, changes.Writer, stopping),
            FollowAsync("week", seen => plan.WhenWeekChangesAsync(seen, stopping, Wait), view => view.Version, WebJson.Default.WeekView, changes.Writer, stopping),
            FollowAsync("cookbook", seen => cookbook.WhenCookbookChangesAsync(seen, stopping, Wait), view => view.Version, WebJson.Default.CookbookView, changes.Writer, stopping));
        try
        {
            while (await NextAsync(changes.Reader, stopping) is { } change)
            {
                yield return change;
            }
        }
        finally
        {
            await ending.CancelAsync();
            await following.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    /// <returns>The next change, or <see langword="null"/> if the page is gone or the app stops.</returns>
    private static async Task<SseItem<string>?> NextAsync(ChannelReader<SseItem<string>> changes, CancellationToken stopping)
    {
        try
        {
            return await changes.ReadAsync(stopping);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    private async Task FollowAsync<TView>(
        string name,
        Func<long, ValueTask<AskOutcome<TView>>> whenChanged,
        Func<TView, long> versionOf,
        JsonTypeInfo<TView> json,
        ChannelWriter<SseItem<string>> changes,
        CancellationToken stopping)
    {
        var seen = -1L;
        while (true)
        {
            switch (await whenChanged(seen))
            {
                case AskOutcome<TView>.Replied { Value: var view } when versionOf(view) != seen:
                    seen = versionOf(view);
                    await changes.WriteAsync(new SseItem<string>(JsonSerializer.Serialize(view, json), name), stopping);
                    break;
                case AskOutcome<TView>.TimedOut or AskOutcome<TView>.Replied:
                    // Something must be written now and then, or nobody notices that the page is gone.
                    await changes.WriteAsync(new SseItem<string>(string.Empty, "still-here"), stopping);
                    break;
                default:
                    // The store is down, or the actor is moving.
                    await Task.Delay(TimeSpan.FromSeconds(1), _time, stopping);
                    break;
            }
        }
    }
}
