using System.Data;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class CollisionRetryTests : ContextHostTests<OrdersContext>
{
    private const string Seed = "seed";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    public CollisionRetryTests(PostgresServer server)
        : base(server, TestHosts.Orders)
    {
    }

    [Fact]
    public async Task WorkUnderRepeatableReadThatCollidesIsRunAgainUntilBothGetThrough()
    {
        await Retried(async (context, token) =>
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

        await Task.WhenAll(Retried(Append), Retried(Append));

        Assert.Equal($"{Seed}++", await Retried((context, token) => context.Items.Select(item => item.ItemName).SingleAsync(token)));
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task ATransactionAFailedAttemptLeftOpenIsRolledBackBeforeTheNext()
    {
        var attempts = 0;

        await Retried(async (context, token) =>
        {
            var transaction = await context.Database.BeginTransactionAsync(token);
            context.Items.Add(new Item { ItemName = $"attempt {++attempts}" });
            await context.SaveChangesAsync(token);
            if (attempts == 1)
            {
                throw PostgresErrors.Collision(PostgresErrors.SerializationFailure);
            }

            await transaction.CommitAsync(token);
            return true;
        });

        Assert.Equal(["attempt 2"], await Retried((context, token) => context.Items.Select(item => item.ItemName).ToListAsync(token)));
    }

    [Fact]
    public async Task WorkThatKeepsCollidingFailsAfterTheLastAttempt()
    {
        var attempts = 0;

        var error = await Assert.ThrowsAsync<PostgresException>(() => Retried<int>((_, _) =>
        {
            attempts++;
            throw PostgresErrors.Collision(PostgresErrors.Deadlock);
        }));

        Assert.Equal(PostgresErrors.Deadlock, error.SqlState);
        Assert.Equal(new CollisionRetrySettings().MaxAttempts, attempts);
    }

    [Fact]
    public async Task AFailureOtherThanACollisionIsNotRunAgain()
    {
        var attempts = 0;

        await Assert.ThrowsAsync<InvalidOperationException>(() => Retried<int>((_, _) =>
        {
            attempts++;
            throw new InvalidOperationException("not a collision");
        }));

        Assert.Equal(1, attempts);
    }

    [Fact]
    public void ADeadlockIsACollision() =>
        Assert.True(BackoffCollisionRetry.IsCollision(new DbUpdateException("save failed", PostgresErrors.Collision(PostgresErrors.Deadlock))));

    [Fact]
    public void AddingPostgresServicesRegistersTheRetry()
    {
        var services = new ServiceCollection().AddPostgresServices();

        Assert.Equal(typeof(BackoffCollisionRetry), Assert.Single(services, d => d.ServiceType == typeof(ICollisionRetry)).ImplementationType);
    }

    [Fact]
    public void AddingPostgresServicesOnTheBuilderRegistersTheRetryAndReturnsTheBuilder()
    {
        var builder = TestHosts.Builder("Host=unused");

        Assert.Same(builder, builder.AddPostgresServices());
        Assert.Equal(typeof(BackoffCollisionRetry), Assert.Single(builder.Services, d => d.ServiceType == typeof(ICollisionRetry)).ImplementationType);
    }

    private Task<T> Retried<T>(Func<OrdersContext, CancellationToken, Task<T>> body) =>
        InScope((services, token) =>
        {
            var context = services.GetRequiredService<OrdersContext>();
            return services.GetRequiredService<ICollisionRetry>().RunAsync(context, attempt => body(context, attempt), token);
        });
}
