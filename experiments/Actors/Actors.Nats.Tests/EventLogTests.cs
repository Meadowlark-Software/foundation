using System.Text;
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;

namespace Meadowlark.Foundation.Actors.Nats.Tests;

public sealed class EventLogTests : IAsyncDisposable
{
    private const string Stream = "order-events";

    private static readonly DateTimeOffset Published = new(2030, 1, 2, 3, 4, 5, 6, TimeSpan.FromHours(7));

    // Its own streams per test, as tests share the server.
    private readonly string _name = $"t{Guid.NewGuid():N}";
    private readonly NatsConnection _nats;

    public EventLogTests(NatsServer server)
    {
        _nats = new NatsConnection(new NatsOpts { Url = server.Url });
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _nats.DisposeAsync();

    [Fact]
    public async Task EventsAreReadInOrderFromAnywhereAndThenAsTheyCome()
    {
        var log = Open();
        await AppendAsync(log, "a", "1", 1);
        await AppendAsync(log, "é/ b.*", "2", 1);
        await AppendAsync(log, "a", "3", 2);

        await using var events = log.ReadAsync(Stream, 1, Cancellation).GetAsyncEnumerator(Cancellation);
        Assert.Equal((2UL, "é/ b.*", "2"), await NextAsync(events));
        Assert.Equal((3UL, "a", "3"), await NextAsync(events));

        var next = NextAsync(events);
        await AppendAsync(log, "c", "4", 1);
        Assert.Equal((4UL, "c", "4"), await next);
        Assert.Equal(4UL, (await log.FindEndAsync(Stream, Cancellation)).Last);
    }

    [Fact]
    public async Task AFullLogRefusesAnEventRatherThanDropTheFirst()
    {
        // Though a stream would drop the first unless told not to.
        var log = Open(config => config with { MaxBytes = 2_000, Discard = StreamConfigDiscard.Old });
        var number = 0UL;

        await Assert.ThrowsAsync<NatsJSApiException>(async () =>
        {
            while (number < 100)
            {
                await AppendAsync(log, "a", $"{number + 1}", ++number);
            }
        });

        Assert.True(number > 2);
        await using var events = log.ReadAsync(Stream, 0, Cancellation).GetAsyncEnumerator(Cancellation);
        Assert.Equal((1UL, "a", "1"), await NextAsync(events));
    }

    [Fact]
    public async Task ARepeatIsNotAddedThoughTheServerHasForgottenItsId()
    {
        // The shortest that a server allows.
        var log = Open(config => config with { DuplicateWindow = TimeSpan.FromMilliseconds(100) });
        await AppendAsync(log, "a", "1", 1);
        await AppendAsync(log, "a", "2", 2);
        await Task.Delay(TimeSpan.FromMilliseconds(500), TimeProvider.System, Cancellation);

        await AppendAsync(log, "a", "2", 2);
        await AppendAsync(Open(), "a", "3", 3);

        Assert.Equal(3UL, (await log.FindEndAsync(Stream, Cancellation)).Last);
    }

    [Fact]
    public async Task AnotherPublishersEventWithALowerNumberIsNoRepeat()
    {
        var log = Open();
        await log.AppendAsync(Stream, "a", "1"u8.ToArray(), Published, new CommandId("one", 5), Cancellation);
        await log.AppendAsync(Stream, "a", "2"u8.ToArray(), Published, new CommandId("other", 1), Cancellation);

        Assert.Equal(2UL, (await log.FindEndAsync(Stream, Cancellation)).Last);
    }

    [Fact]
    public async Task AnEventIsRefusedIfAnotherCameSinceTheLastWasLookedAt()
    {
        // As one from a process that was frozen in between.
        var log = Open();
        await log.FindEndAsync(Stream, Cancellation);

        var added = await Task.WhenAll(Enumerable.Range(0, 20).Select(async each =>
        {
            try
            {
                await log.AppendAsync(Stream, "a", "1"u8.ToArray(), Published, new CommandId($"{each}", 1), Cancellation);
                return true;
            }
            catch (NatsJSApiException)
            {
                return false;
            }
        }));

        Assert.Contains(false, added);
        Assert.Equal((ulong)added.Count(each => each), (await log.FindEndAsync(Stream, Cancellation)).Last);
    }

    [Fact]
    public async Task AnEventOfAnotherServiceWithoutOurIdIsReadAndDoesNotStopOurs()
    {
        var log = Open();
        await log.FindEndAsync(Stream, Cancellation);
        (await new NatsJSContext(_nats).PublishAsync($"{_name}.{Stream}.a", Encoding.UTF8.GetBytes("0"), cancellationToken: Cancellation)).EnsureSuccess();
        await AppendAsync(log, "a", "1", 1);

        await using var events = log.ReadAsync(Stream, 0, Cancellation).GetAsyncEnumerator(Cancellation);
        Assert.Equal((1UL, "a", "0"), await NextAsync(events));
        Assert.Equal((2UL, "a", "1"), await NextAsync(events));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("yesterday")]
    public async Task AnEventIsAsOldAsItsPublisherSaysOrElseAsItsPlaceInTheLog(string? header)
    {
        var log = Open();
        await AppendAsync(log, "a", "1", 1);
        var headers = new NatsHeaders();
        if (header is not null)
        {
            headers["Published-At"] = header;
        }

        (await new NatsJSContext(_nats).PublishAsync($"{_name}.{Stream}.a", "2"u8.ToArray(), headers: headers, cancellationToken: Cancellation)).EnsureSuccess();

        // Read twice, as a projection that is worked out again does.
        var first = await PublishedAtAsync(log);
        Assert.Equal(first, await PublishedAtAsync(log));
        Assert.Equal(Published, first[0]);
        Assert.InRange(TimeProvider.System.GetUtcNow() - first[1], TimeSpan.FromMinutes(-5), TimeSpan.FromMinutes(5));
    }

    [Fact]
    public async Task AStreamMadeAgainIsAnotherLog()
    {
        var log = Open();
        var before = await log.FindEndAsync(Stream, Cancellation);
        await new NatsJSContext(_nats).DeleteStreamAsync($"{_name}-{Stream}", Cancellation);

        var after = await Open().FindEndAsync(Stream, Cancellation);

        Assert.NotEqual(before.Log, after.Log);
    }

    private static ValueTask AppendAsync(NatsEventLog log, string key, string json, ulong number) =>
        log.AppendAsync(Stream, key, Encoding.UTF8.GetBytes(json), Published, new CommandId($"/boxes/{key}@1", number), Cancellation);

    private static async Task<(ulong Number, string Key, string Json)> NextAsync(IAsyncEnumerator<LoggedEvent> events)
    {
        Assert.True(await events.MoveNextAsync());
        return (events.Current.Number, events.Current.Key, Encoding.UTF8.GetString(events.Current.Json));
    }

    private static async Task<List<DateTimeOffset>> PublishedAtAsync(NatsEventLog log)
    {
        var found = new List<DateTimeOffset>();
        await foreach (var each in log.ReadAsync(Stream, 0, Cancellation))
        {
            found.Add(each.PublishedAt);
            if (found.Count == 2)
            {
                break;
            }
        }

        return found;
    }

    private NatsEventLog Open(Func<StreamConfig, StreamConfig>? configure = null) =>
        new(_nats, _name, config => (configure?.Invoke(config) ?? config) with { Storage = StreamConfigStorage.Memory });
}
