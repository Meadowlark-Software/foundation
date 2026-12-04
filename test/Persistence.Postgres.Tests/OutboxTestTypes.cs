using Meadowlark.Foundation.Persistence.Postgres.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

/// <summary>A context with an outbox, in the <c>shop</c> schema; its tests create its tables from the model.</summary>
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

/// <summary>An event the shop's outbox carries.</summary>
public sealed record ItemAdded(string ItemName, int Quantity);

/// <summary>Another event the shop's outbox carries.</summary>
public sealed record ItemRemoved(string ItemName);

/// <summary>What the handlers were given, and the failures they are told to throw first.</summary>
public sealed class Deliveries
{
    private readonly List<object> _handled = [];
    private int _failuresLeft;

    public IReadOnlyList<object> Handled => _handled;

    public void FailNext(int times) => _failuresLeft = times;

    public void Record(object message)
    {
        if (_failuresLeft > 0)
        {
            _failuresLeft--;
            throw new InvalidOperationException("The handler was told to fail.");
        }

        _handled.Add(message);
    }
}

/// <summary>Records each <see cref="ItemAdded"/> in <see cref="Deliveries"/>.</summary>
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

/// <summary>Records each <see cref="ItemRemoved"/> in <see cref="Deliveries"/>.</summary>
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
