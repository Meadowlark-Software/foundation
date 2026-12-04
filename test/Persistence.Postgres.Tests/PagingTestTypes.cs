using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

/// <summary>An order, to page through.</summary>
public sealed class Order
{
    public long Id { get; set; }

    public DateTimeOffset PlacedAt { get; set; }

    public required string Customer { get; set; }
}

/// <summary>A context in the <c>ledger</c> schema, for paging; its tests create its table from the model.</summary>
public sealed class LedgerContext : DbContext
{
    public const string Schema = "ledger";

    public LedgerContext(DbContextOptions<LedgerContext> options)
        : base(options)
    {
    }

    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<Order>().HasIndex(order => new { order.PlacedAt, order.Id });
    }
}
