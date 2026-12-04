using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

/// <summary>A row of the test contexts.</summary>
public sealed class Item
{
    public int Id { get; set; }

    public required string ItemName { get; set; }
}

/// <summary>A context in the <c>orders</c> schema, with one migration.</summary>
public sealed class OrdersContext : DbContext
{
    public const string Schema = "orders";

    public OrdersContext(DbContextOptions<OrdersContext> options)
        : base(options)
    {
    }

    public DbSet<Item> Items => Set<Item>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        // The migrations are written by hand, so there is no model snapshot to compare with.
        optionsBuilder.ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning));

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.HasDefaultSchema(Schema);
}

/// <summary>A context in the <c>stock</c> schema, with one migration.</summary>
public sealed class StockContext : DbContext
{
    public const string Schema = "stock";

    public StockContext(DbContextOptions<StockContext> options)
        : base(options)
    {
    }

    public DbSet<Item> Items => Set<Item>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning));

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.HasDefaultSchema(Schema);
}

/// <summary>Creates the orders schema and its table.</summary>
[DbContext(typeof(OrdersContext))]
[Migration("20261203000000_CreateOrders")]
public sealed class CreateOrders : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => ItemsTable.Create(migrationBuilder, OrdersContext.Schema);
}

/// <summary>Creates the stock schema and its table.</summary>
[DbContext(typeof(StockContext))]
[Migration("20261203000000_CreateStock")]
public sealed class CreateStock : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => ItemsTable.Create(migrationBuilder, StockContext.Schema);
}

/// <summary>The table both migrations create, in their own schemas.</summary>
internal static class ItemsTable
{
    public static void Create(MigrationBuilder migrationBuilder, string schema)
    {
        migrationBuilder.EnsureSchema(schema);
        migrationBuilder.CreateTable(
            name: "Items",
            schema: schema,
            columns: table => new
            {
                Id = table.Column<int>(nullable: false).Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                ItemName = table.Column<string>(nullable: false),
            },
            constraints: table => table.PrimaryKey("PK_Items", item => item.Id));
    }
}
