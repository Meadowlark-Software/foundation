using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class SerializableWorkTests : IAsyncLifetime
{
    private const string SerializationFailure = "40001";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly PostgresServer _server;
    private readonly RetryingSerializableWork _work = new(new BackoffCollisionRetry(TimeProvider.System));
    private IHost? _host;

    public SerializableWorkTests(PostgresServer server)
    {
        _server = server;
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private IHost Host => _host ?? throw new InvalidOperationException("The host is made in InitializeAsync.");

    public async ValueTask InitializeAsync()
    {
        var builder = TestHosts.Builder(await _server.CreateDatabaseAsync(Token));
        builder.AddPostgresContext<OrdersContext>(TestHosts.Orders);
        _host = builder.Build();
        await using var scope = _host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OrdersContext>().Database.MigrateAsync(Token);
    }

    public ValueTask DisposeAsync()
    {
        _host?.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task WorkThatCollidesIsRunAgainUntilBothGetThrough()
    {
        // Each reads the count, waits until the other has read it too, then adds a row named after the count it saw:
        // Postgres lets one commit and fails the other, which reads again and sees the first's row.
        var bothRead = new Barrier(2);
        var attempts = 0;

        async Task<string> AddNext(OrdersContext context, CancellationToken token)
        {
            var count = await context.Items.CountAsync(token);
            if (Interlocked.Increment(ref attempts) <= 2)
            {
                await Task.Run(() => bothRead.SignalAndWait(Patience, token), token);
            }

            context.Items.Add(new Item { ItemName = $"item {count + 1}" });
            await context.SaveChangesAsync(token);
            await context.Database.CommitTransactionAsync(token);
            return context.Items.Local.Single().ItemName;
        }

        var added = await Task.WhenAll(InScope(AddNext), InScope(AddNext));

        Assert.Equal(["item 1", "item 2"], added.Order(StringComparer.Ordinal));
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task ABodyThatDoesNotCommitLeavesNothingBehind()
    {
        await InScope(async (context, token) =>
        {
            context.Items.Add(new Item { ItemName = "abandoned" });
            await context.SaveChangesAsync(token);
            return true;
        });

        Assert.Equal(0, await InScope((context, token) => context.Items.CountAsync(token)));
    }

    [Fact]
    public async Task AFailureOtherThanACollisionIsNotRunAgain()
    {
        var attempts = 0;

        await Assert.ThrowsAsync<InvalidOperationException>(() => InScope<int>((_, _) =>
        {
            attempts++;
            throw new InvalidOperationException("not a collision");
        }));

        Assert.Equal(1, attempts);
    }

    [Fact]
    public async Task WorkThatKeepsCollidingFailsAfterTheLastAttempt()
    {
        var attempts = 0;

        var error = await Assert.ThrowsAsync<PostgresException>(() => InScope<int>((_, _) =>
        {
            attempts++;
            throw Collision();
        }));

        Assert.Equal(SerializationFailure, error.SqlState);
        Assert.Equal(BackoffCollisionRetry.MaxAttempts, attempts);
    }

    [Fact]
    public void ACollisionIsFoundInsideTheExceptionsEntityFrameworkWrapsItIn() =>
        Assert.True(BackoffCollisionRetry.IsCollision(new DbUpdateException("save failed", Collision())));

    private static PostgresException Collision() =>
        new("could not serialize access", "ERROR", "ERROR", SerializationFailure);

    private async Task<T> InScope<T>(Func<OrdersContext, CancellationToken, Task<T>> body)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<OrdersContext>();
        return await _work.RunAsync(context, token => body(context, token), Token);
    }
}
