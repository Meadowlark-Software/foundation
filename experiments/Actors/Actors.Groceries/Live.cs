using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading.Channels;

namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Follows what one page shows: the list, a week and the cookbook, each as it is now and whenever it changes.</summary>
internal sealed class Live
{
    // Soon, as some hosts end every connection after a few minutes.
    private static readonly TimeSpan Reconnect = TimeSpan.FromSeconds(1);

    // Shorter than what lies between may take a silent connection for dead.
    private static readonly TimeSpan Beat = TimeSpan.FromSeconds(25);

    private readonly IActors _node;
    private readonly TimeProvider _time;
    private readonly CancellationToken _closing;

    /// <param name="node">Reaches the actors.</param>
    /// <param name="time">The clock.</param>
    /// <param name="closing">Cancelled when the app stops, which would otherwise wait for each open page.</param>
    public Live(IActors node, TimeProvider time, CancellationToken closing)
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
        var following = Task.WhenAll(
            WriteAsync("list", _node.Get(GroceryMessage.Kind, HouseholdId.Home).FollowGroceries(stopping), WebJson.Default.GroceryView, changes, stopping),
            WriteAsync("week", _node.Get(WeekMessage.Kind, week).FollowWeek(stopping), WebJson.Default.WeekState, changes, stopping),
            WriteAsync("cookbook", _node.Get(CookbookMessage.Kind, HouseholdId.Home).FollowCookbook(stopping), WebJson.Default.CookbookState, changes, stopping),
            BeatAsync(changes, stopping));
        try
        {
            while (await NextAsync(changes, stopping) is { } change)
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

    private static async Task WriteAsync<TView>(
        string name, IAsyncEnumerable<TView> views, JsonTypeInfo<TView> json, ChannelWriter<SseItem<string>> changes, CancellationToken stopping)
    {
        await foreach (var view in views)
        {
            await changes.WriteAsync(new SseItem<string>(JsonSerializer.Serialize(view, json), name) { ReconnectionInterval = Reconnect }, stopping);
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

    // Something must be written now and then, or nobody notices that the page is gone.
    private async Task BeatAsync(ChannelWriter<SseItem<string>> changes, CancellationToken stopping)
    {
        while (true)
        {
            await Task.Delay(Beat, _time, stopping);
            await changes.WriteAsync(new SseItem<string>(string.Empty, "still-here"), stopping);
        }
    }
}
