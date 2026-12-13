using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class Order
{
    public long Id { get; set; }

    public DateTimeOffset PlacedAt { get; set; }

    public required string Customer { get; set; }

    /// <summary>In a <c>timestamp with time zone</c> column, so its kind must be UTC.</summary>
    public DateTime PaidAt { get; set; }

    /// <summary>In a <c>timestamp without time zone</c> column, so its kind must not be UTC.</summary>
    public DateTime DueAt { get; set; }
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
        modelBuilder.Entity<Order>().Property(order => order.DueAt).HasColumnType("timestamp without time zone");
    }
}
