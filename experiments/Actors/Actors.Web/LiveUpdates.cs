using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Actors.Web;

/// <summary>Sends a page what some actors answer now, and again whenever that changes, as server-sent events.</summary>
/// <remarks>
/// The browser's <c>EventSource</c> connects again by itself, and is then sent all of it anew. So the connection ends when the app stops, and when anything can no
/// longer be followed. Something is sent now and then, so that neither side takes a silent connection for dead.
/// </remarks>
public sealed partial class LiveUpdates : IResult
{
    // Soon, as some hosts end every connection after a few minutes.
    private static readonly TimeSpan Reconnect = TimeSpan.FromSeconds(1);

    // Shorter than what lies between may take a silent connection for dead.
    private static readonly TimeSpan Beat = TimeSpan.FromSeconds(25);

    private readonly List<Func<JsonSerializerOptions, ChannelWriter<SseItem<string>>, CancellationToken, Task>> _sources = [];

    /// <summary>Has the page follow an actor.</summary>
    /// <typeparam name="TView">What the actor answers.</typeparam>
    /// <param name="name">The name of the event that the page listens for.</param>
    /// <param name="follow">Follows it, such as <c>cart.FollowTotal</c>.</param>
    /// <returns>This, to add more.</returns>
    public LiveUpdates Add<TView>(string name, Func<CancellationToken, IAsyncEnumerable<TView>> follow)
    {
        _sources.Add(async (options, changes, stopping) =>
        {
            var json = options.GetTypeInfo<TView>();
            await foreach (var view in follow(stopping).ConfigureAwait(false))
            {
                await changes.WriteAsync(new SseItem<string>(JsonSerializer.Serialize(view, json), name) { ReconnectionInterval = Reconnect }, stopping).ConfigureAwait(false);
            }
        });
        return this;
    }

    /// <inheritdoc/>
    public Task ExecuteAsync(HttpContext httpContext) =>
        TypedResults.ServerSentEvents(FollowAsync(httpContext.RequestServices, httpContext.RequestAborted)).ExecuteAsync(httpContext);

    private async IAsyncEnumerable<SseItem<string>> FollowAsync(IServiceProvider services, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // Few, as a page that reads slowly needs only the latest.
        var changes = Channel.CreateBounded<SseItem<string>>(8);
        var options = services.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;
        using var ending = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping);
        var stopping = ending.Token;
        var following = Task.WhenAll(
        [
            BeatAsync(changes, services.GetRequiredService<TimeProvider>(), stopping),
            .. _sources.Select(source => EndIfItFailsAsync(source(options, changes, stopping), ending, services.GetRequiredService<ILogger<LiveUpdates>>())),
        ]);
        try
        {
            while (await NextAsync(changes, stopping).ConfigureAwait(false) is { } change)
            {
                yield return change;
            }
        }
        finally
        {
            await ending.CancelAsync().ConfigureAwait(false);
            await following.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    // Otherwise the page would go on showing what it was sent last, as if nothing had changed since.
    private static async Task EndIfItFailsAsync(Task source, CancellationTokenSource ending, ILogger logger)
    {
        try
        {
            await source.ConfigureAwait(false);
        }
        catch (Exception error) when (!ending.IsCancellationRequested)
        {
            LogFailed(logger, error);
            await ending.CancelAsync().ConfigureAwait(false);
        }
    }

    /// <returns>The next change, or <see langword="null"/> if the page is gone or the app stops.</returns>
    private static async Task<SseItem<string>?> NextAsync(ChannelReader<SseItem<string>> changes, CancellationToken stopping)
    {
        try
        {
            return await changes.ReadAsync(stopping).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    // Something must be written now and then, or nobody notices that the page is gone.
    private static async Task BeatAsync(ChannelWriter<SseItem<string>> changes, TimeProvider time, CancellationToken stopping)
    {
        while (true)
        {
            await Task.Delay(Beat, time, stopping).ConfigureAwait(false);
            await changes.WriteAsync(new SseItem<string>(string.Empty, "still-here"), stopping).ConfigureAwait(false);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Something that a page follows failed, so its connection ends, and it connects again.")]
    private static partial void LogFailed(ILogger logger, Exception error);
}
