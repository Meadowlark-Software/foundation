using System.Diagnostics;
using Meadowlark.Foundation.Jobs;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Foundation.Persistence.Postgres.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class OutboxTests : ContextHostTests<ShopContext>
{
    private const int BatchSize = 3;
    private const int MaxAttempts = 3;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);
    private static readonly PostgresContext Shop = new() { ConnectionStringName = TestHosts.OrdersConnection };

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.Zero));
    private readonly Deliveries _deliveries = new();

    public OutboxTests(PostgresServer server)
        : base(server, Shop)
    {
    }

    protected override void Register(HostApplicationBuilder builder)
    {
        builder.Services.AddSingleton<TimeProvider>(_time);
        builder.Services.AddSingleton(_deliveries);
        builder.AddOutbox<ShopContext>(new OutboxSettings { JobName = "shop-outbox", PollInterval = PollInterval, BatchSize = BatchSize, MaxAttempts = MaxAttempts });
        builder.AddOutboxEvent<ShopContext, ItemAdded, ItemAddedHandler>("item-added");
        builder.AddOutboxEvent<ShopContext, ItemRemoved, ItemRemovedHandler>("item-removed");
    }

    [Fact]
    public async Task AnEventSavedWithTheDataIsDeliveredOnceAndRemoved()
    {
        await SaveAsync(new ItemAdded("kettle", 2));

        var pass = await PassAsync();

        Assert.Equal(JobPass.After(PollInterval, "1 delivered, 0 failed"), pass);
        Assert.Equal([new ItemAdded("kettle", 2)], _deliveries.Handled);
        Assert.Empty(await WaitingAsync());
        Assert.Equal(1, await InScope((services, token) => services.GetRequiredService<ShopContext>().Items.CountAsync(token)));

        Assert.Equal(JobPass.After(PollInterval), await PassAsync());
        Assert.Single(_deliveries.Handled);
    }

    [Fact]
    public async Task EventsAreDeliveredOldestFirstToTheirOwnHandlers()
    {
        await SaveAsync(new ItemAdded("kettle", 1), new ItemRemoved("toaster"));
        await SaveAsync(new ItemAdded("mug", 4));

        await PassAsync();

        Assert.Equal([new ItemAdded("kettle", 1), new ItemRemoved("toaster"), new ItemAdded("mug", 4)], _deliveries.Handled);
    }

    [Fact]
    public async Task AnEventWhoseTransactionRollsBackIsNeverDelivered()
    {
        await InScope(async (services, token) =>
        {
            var context = services.GetRequiredService<ShopContext>();
            await using var transaction = await context.Database.BeginTransactionAsync(token);
            context.Items.Add(new Item { ItemName = "kettle" });
            services.GetRequiredService<IOutbox<ShopContext>>().Add(new ItemAdded("kettle", 1));
            await context.SaveChangesAsync(token);
            await transaction.RollbackAsync(token);
            return true;
        });

        Assert.Equal(JobPass.After(PollInterval), await PassAsync());
        Assert.Empty(_deliveries.Handled);
        Assert.Empty(await WaitingAsync());
    }

    [Fact]
    public async Task AFailedDeliveryIsKeptWithItsErrorAndTriedAgainOnceItsWaitIsOver()
    {
        await SaveAsync(new ItemAdded("kettle", 1));
        _deliveries.FailNext(1);

        Assert.Equal(JobPass.After(PollInterval, "0 delivered, 1 failed"), await PassAsync());
        var failed = Assert.Single(await WaitingAsync());
        Assert.Equal(1, failed.Attempts);
        Assert.Equal(_time.GetUtcNow() + TimeSpan.FromSeconds(10), failed.NextAttemptAt);
        Assert.Equal("InvalidOperationException: The handler was told to fail.", failed.LastError);

        _time.Advance(TimeSpan.FromSeconds(9));
        await PassAsync();
        Assert.Empty(_deliveries.Handled);

        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(JobPass.After(PollInterval, "1 delivered, 0 failed"), await PassAsync());
        Assert.Equal([new ItemAdded("kettle", 1)], _deliveries.Handled);
        Assert.Empty(await WaitingAsync());
    }

    [Fact]
    public async Task AnEventThatFailsEveryAttemptIsSetAsideAsStuckUntilItIsTriedAgain()
    {
        await SaveAsync(new ItemAdded("kettle", 1));
        _deliveries.FailNext(MaxAttempts);
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            await PassAsync();
            _time.Advance(TimeSpan.FromHours(1));
        }

        Assert.Equal(JobPass.After(PollInterval), await PassAsync());
        var stuck = Assert.Single(await InScope((services, token) => services.GetRequiredService<IStuckOutboxMessages<ShopContext>>().ListAsync(token)));
        Assert.Equal(("item-added", MaxAttempts, "InvalidOperationException: The handler was told to fail."), (stuck.Type, stuck.Attempts, stuck.LastError));
        Assert.False(await InScope((services, token) => services.GetRequiredService<IStuckOutboxMessages<ShopContext>>().RetryAsync(stuck.Id + 1, token)));

        Assert.Equal(1, await InScope((services, token) => services.GetRequiredService<IStuckOutboxMessages<ShopContext>>().RetryAllAsync(token)));
        Assert.Equal(JobPass.After(PollInterval, "1 delivered, 0 failed"), await PassAsync());
        Assert.Equal([new ItemAdded("kettle", 1)], _deliveries.Handled);
        Assert.Empty(await WaitingAsync());
    }

    [Fact]
    public async Task AFailureLeavesTheEventsAfterItToBeDelivered()
    {
        await SaveAsync(new ItemAdded("kettle", 1), new ItemAdded("mug", 2));
        _deliveries.FailNext(1);

        Assert.Equal(JobPass.After(PollInterval, "1 delivered, 1 failed"), await PassAsync());
        Assert.Equal([new ItemAdded("mug", 2)], _deliveries.Handled);
    }

    [Fact]
    public async Task EachDeliveryIsASpanWithItsOutcomeAroundWhatItsHandlerDoes()
    {
        var source = Host.Services.GetRequiredService<OutboxTelemetry>().Source;
        var spans = new List<Activity>();
        // Listens to this host's own source, so spans from a concurrent test's source of the same name are not recorded.
        using var listener = new ActivityListener();
        listener.ShouldListenTo = other => ReferenceEquals(other, source);
        listener.Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded;
        listener.ActivityStopped = spans.Add;
        ActivitySource.AddActivityListener(listener);
        await SaveAsync(new ItemAdded("kettle", 1), new ItemRemoved("toaster"));
        _deliveries.FailNext(1);

        await PassAsync();

        Assert.Equal(["deliver item-added", "deliver item-removed"], spans.Select(span => span.DisplayName));
        Assert.Equal(["failed", "delivered"], spans.Select(span => span.GetTagItem("outcome")));
        Assert.All(spans, span => Assert.Equal("shop-outbox", span.GetTagItem("outbox")));
        Assert.Equal([ActivityStatusCode.Error, ActivityStatusCode.Unset], spans.Select(span => span.Status));
        Assert.Equal(spans[1].SpanId, _deliveries.LastWithin?.SpanId);
    }

    [Fact]
    public async Task AnEventOfATypeNoLongerCarriedIsKeptAndReported()
    {
        await InScope((services, token) => services.GetRequiredService<ShopContext>().Database.ExecuteSqlRawAsync(
            $"""insert into {ShopContext.Schema}.{OutboxModelBuilderExtensions.TableName} (type, payload, created_at, attempts, next_attempt_at) values ('item-sold', 'null', '2026-12-03T08:00:00Z', 0, '2026-12-03T08:00:00Z')""",
            token));

        Assert.Equal(JobPass.After(PollInterval, "0 delivered, 1 failed"), await PassAsync());
        var kept = Assert.Single(await WaitingAsync());
        Assert.Equal("InvalidOperationException: No event type of ShopContext's outbox is named 'item-sold'.", kept.LastError);
    }

    [Fact]
    public async Task AFullBatchAsksForTheNextPassAtOnce()
    {
        await SaveAsync(new ItemAdded("a", 1), new ItemAdded("b", 1), new ItemAdded("c", 1), new ItemAdded("d", 1));

        Assert.Equal(JobPass.Again("3 delivered, 0 failed"), await PassAsync());
        Assert.Equal(JobPass.After(PollInterval, "1 delivered, 0 failed"), await PassAsync());
        Assert.Equal(4, _deliveries.Handled.Count);
    }

    [Fact]
    public async Task AddingAnEventTypeTheOutboxDoesNotCarryThrows()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => InScope((services, _) =>
        {
            services.GetRequiredService<IOutbox<ShopContext>>().Add(new Item { ItemName = "kettle" });
            return Task.FromResult(true);
        }));

        Assert.Equal("Item is not an event of ShopContext's outbox. Add it with AddOutboxEvent.", exception.Message);
    }

    [Theory]
    [InlineData(1, 10)]
    [InlineData(2, 20)]
    [InlineData(3, 40)]
    [InlineData(9, 2560)]
    [InlineData(10, 3600)]
    [InlineData(1000, 3600)]
    public void EachFailureDoublesTheWaitUpToAnHour(int failures, int seconds) =>
        Assert.Equal(TimeSpan.FromSeconds(seconds), OutboxDeliveryJob<ShopContext>.RetryAfter(new OutboxSettings(), failures));

    private async Task SaveAsync(params object[] events) => await InScope(async (services, token) =>
    {
        var context = services.GetRequiredService<ShopContext>();
        var outbox = services.GetRequiredService<IOutbox<ShopContext>>();
        foreach (var message in events)
        {
            context.Items.Add(new Item { ItemName = message.ToString() ?? "item" });
            switch (message)
            {
                case ItemAdded added:
                    outbox.Add(added);
                    break;
                case ItemRemoved removed:
                    outbox.Add(removed);
                    break;
            }
        }

        await context.SaveChangesAsync(token);
        return true;
    });

    private Task<JobPass> PassAsync() =>
        InScope((services, token) => services.GetRequiredService<OutboxDeliveryJob<ShopContext>>().RunPassAsync(token));

    private Task<List<OutboxMessage>> WaitingAsync() =>
        InScope((services, token) => services.GetRequiredService<ShopContext>().Set<OutboxMessage>()
            .AsNoTracking()
            .OrderBy(message => message.Id)
            .ToListAsync(token));

    protected override Task PrepareAsync(ShopContext context, CancellationToken cancellationToken) =>
        context.Database.EnsureCreatedAsync(cancellationToken);
}
