using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class Order
{
    public long Id { get; set; }

    public DateTimeOffset PlacedAt { get; set; }

    public required string Customer { get; set; }
}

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
