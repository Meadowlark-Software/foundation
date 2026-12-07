using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class SerializableWorkTests : ContextHostTests<OrdersContext>
{
    private const string SerializationFailure = "40001";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly RetryingSerializableWork _work = new(new BackoffCollisionRetry(TimeProvider.System));

    public SerializableWorkTests(PostgresServer server)
        : base(server, TestHosts.Orders)
    {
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

        var added = await Task.WhenAll(Serialized(AddNext), Serialized(AddNext));

        Assert.Equal(["item 1", "item 2"], added.Order(StringComparer.Ordinal));
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task ABodyThatDoesNotCommitLeavesNothingBehind()
    {
        await Serialized(async (context, token) =>
        {
            context.Items.Add(new Item { ItemName = "abandoned" });
            await context.SaveChangesAsync(token);
            return true;
        });

        Assert.Equal(0, await Serialized((context, token) => context.Items.CountAsync(token)));
    }

    [Fact]
    public async Task AFailureOtherThanACollisionIsNotRunAgain()
    {
        var attempts = 0;

        await Assert.ThrowsAsync<InvalidOperationException>(() => Serialized<int>((_, _) =>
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

        var error = await Assert.ThrowsAsync<PostgresException>(() => Serialized<int>((_, _) =>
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

    protected override Task PrepareAsync(OrdersContext context, CancellationToken cancellationToken) =>
        context.Database.MigrateAsync(cancellationToken);

    private Task<T> Serialized<T>(Func<OrdersContext, CancellationToken, Task<T>> body) =>
        InScope((services, token) =>
        {
            var context = services.GetRequiredService<OrdersContext>();
            return _work.RunAsync(context, attempt => body(context, attempt), token);
        });
}
