using System.Diagnostics;
using Meadowlark.Foundation.Persistence.Postgres.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class ShopContext : DbContext
{
    public const string Schema = "shop";

    public ShopContext(DbContextOptions<ShopContext> options)
        : base(options)
    {
    }

    public DbSet<Item> Items => Set<Item>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.HasDefaultSchema(Schema).HasOutbox();
}

public sealed record ItemAdded(string ItemName, int Quantity);

public sealed record ItemRemoved(string ItemName);

public sealed class Deliveries
{
    private readonly List<object> _handled = [];
    private int _failuresLeft;

    public IReadOnlyList<object> Handled => _handled;

    public Activity? LastWithin { get; private set; }

    public void FailNext(int times) => _failuresLeft = times;

    public void Record(object message)
    {
        LastWithin = Activity.Current;
        if (_failuresLeft > 0)
        {
            _failuresLeft--;
            throw new InvalidOperationException("The handler was told to fail.");
        }

        _handled.Add(message);
    }
}

public sealed class ItemAddedHandler : IOutboxHandler<ItemAdded>
{
    private readonly Deliveries _deliveries;

    public ItemAddedHandler(Deliveries deliveries)
    {
        _deliveries = deliveries;
    }

    public Task HandleAsync(ItemAdded message, CancellationToken cancellationToken)
    {
        _deliveries.Record(message);
        return Task.CompletedTask;
    }
}

public sealed class ItemRemovedHandler : IOutboxHandler<ItemRemoved>
{
    private readonly Deliveries _deliveries;

    public ItemRemovedHandler(Deliveries deliveries)
    {
        _deliveries = deliveries;
    }

    public Task HandleAsync(ItemRemoved message, CancellationToken cancellationToken)
    {
        _deliveries.Record(message);
        return Task.CompletedTask;
    }
}
