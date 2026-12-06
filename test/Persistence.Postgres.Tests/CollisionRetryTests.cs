using System.Data;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class CollisionRetryTests : IAsyncLifetime
{
    private const string Deadlock = "40P01";
    private const string SerializationFailure = "40001";
    private const string Seed = "seed";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly PostgresServer _server;
    private IHost? _host;

    public CollisionRetryTests(PostgresServer server)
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
    public async Task WorkUnderRepeatableReadThatCollidesIsRunAgainUntilBothGetThrough()
    {
        await InScope(async (context, token) =>
        {
            context.Items.Add(new Item { ItemName = Seed });
            return await context.SaveChangesAsync(token);
        });

        // Each reads the row in a Repeatable Read transaction of its own, waits until the other has read it too, then
        // changes it: Postgres lets one commit and fails the other, which reads again and sees the first's change.
        var bothRead = new Barrier(2);
        var attempts = 0;

        async Task<bool> Append(OrdersContext context, CancellationToken token)
        {
            await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token);
            var item = await context.Items.SingleAsync(token);
            if (Interlocked.Increment(ref attempts) <= 2)
            {
                await Task.Run(() => bothRead.SignalAndWait(Patience, token), token);
            }

            item.ItemName += "+";
            await context.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return true;
        }

        await Task.WhenAll(InScope(Append), InScope(Append));

        Assert.Equal($"{Seed}++", await InScope((context, token) => context.Items.Select(item => item.ItemName).SingleAsync(token)));
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task ATransactionAFailedAttemptLeftOpenIsRolledBackBeforeTheNext()
    {
        var attempts = 0;

        await InScope(async (context, token) =>
        {
            var transaction = await context.Database.BeginTransactionAsync(token);
            context.Items.Add(new Item { ItemName = $"attempt {++attempts}" });
            await context.SaveChangesAsync(token);
            if (attempts == 1)
            {
                throw Collision(SerializationFailure);
            }

            await transaction.CommitAsync(token);
            return true;
        });

        Assert.Equal(["attempt 2"], await InScope((context, token) => context.Items.Select(item => item.ItemName).ToListAsync(token)));
    }

    [Fact]
    public async Task WorkThatKeepsCollidingFailsAfterTheLastAttempt()
    {
        var attempts = 0;

        var error = await Assert.ThrowsAsync<PostgresException>(() => InScope<int>((_, _) =>
        {
            attempts++;
            throw Collision(Deadlock);
        }));

        Assert.Equal(Deadlock, error.SqlState);
        Assert.Equal(BackoffCollisionRetry.MaxAttempts, attempts);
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
    public void ADeadlockIsACollision() =>
        Assert.True(BackoffCollisionRetry.IsCollision(new DbUpdateException("save failed", Collision(Deadlock))));

    [Fact]
    public void AddingPostgresServicesRegistersTheRetry()
    {
        var services = new ServiceCollection().AddPostgresServices();

        Assert.Equal(typeof(BackoffCollisionRetry), Assert.Single(services, d => d.ServiceType == typeof(ICollisionRetry)).ImplementationType);
    }

    private static PostgresException Collision(string sqlState) =>
        new("collided", "ERROR", "ERROR", sqlState);

    private async Task<T> InScope<T>(Func<OrdersContext, CancellationToken, Task<T>> body)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<OrdersContext>();
        var retry = scope.ServiceProvider.GetRequiredService<ICollisionRetry>();
        return await retry.RunAsync(context, token => body(context, token), Token);
    }
}
