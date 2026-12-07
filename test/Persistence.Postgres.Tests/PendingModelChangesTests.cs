using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class Entry
{
    public int Id { get; set; }

    public required string Note { get; set; }
}

// Its snapshot gives its table EF's names, as a database migrated before snake_case names were the default has them.
public sealed class JournalContext : DbContext
{
    public const string Schema = "journal";

    public JournalContext(DbContextOptions<JournalContext> options)
        : base(options)
    {
    }

    public DbSet<Entry> Entries => Set<Entry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.HasDefaultSchema(Schema);
}

[DbContext(typeof(JournalContext))]
public sealed class JournalContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(JournalContext.Schema).HasAnnotation("Relational:MaxIdentifierLength", 63);
        modelBuilder.UseIdentityByDefaultColumns();
        modelBuilder.Entity(typeof(Entry).FullName!, entry =>
        {
            entry.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("integer").UseIdentityByDefaultColumn();
            entry.Property<string>("Note").IsRequired().HasColumnType("text");
            entry.HasKey("Id");
            entry.ToTable("Entries", JournalContext.Schema);
        });
    }
}

public sealed class PendingModelChangesTests
{
    // A context migrated before snake_case names were the default, registered as the package now registers it, would
    // have its next migration rename every table, and the deploy's migration job refuses it; the test shows it first.
    [Fact]
    public void AContextRegisteredWithNamesItsMigrationsDoNotHaveHasPendingModelChanges()
    {
        using var host = MigrationHost(new PostgresContext { ConnectionStringName = TestHosts.OrdersConnection });

        Assert.Equal([typeof(JournalContext)], host.Services.ContextsWithPendingModelChanges());
    }

    [Fact]
    public void AContextRegisteredAsItsMigrationsWereMadeHasNone()
    {
        using var host = MigrationHost(new PostgresContext { ConnectionStringName = TestHosts.OrdersConnection, SnakeCaseNames = false });

        Assert.Empty(host.Services.ContextsWithPendingModelChanges());
    }

    // EF's own error names only the assembly it could not load, from deep inside the container.
    [Fact]
    public void AContextWhoseMigrationsCannotBeLoadedNamesTheContextAndTheAssembly()
    {
        using var host = MigrationHost(new PostgresContext
        {
            ConnectionStringName = TestHosts.OrdersConnection,
            SnakeCaseNames = false,
            MigrationsAssembly = "Journal.Migrations",
        });

        var exception = Assert.Throws<InvalidOperationException>(() => host.Services.ContextsWithPendingModelChanges());

        Assert.Contains("JournalContext's migrations are in Journal.Migrations, which cannot be loaded here", exception.Message, StringComparison.Ordinal);
        Assert.IsType<FileNotFoundException>(exception.InnerException);
    }

    // Registering a context needs a connection string; the check reads only the model and the snapshot.
    private static IHost MigrationHost(PostgresContext journal)
    {
        var builder = TestHosts.Builder("Host=unused");
        builder.AddPostgresContext<JournalContext>(journal with { ReadinessCheck = false });
        builder.AddPostgresMigration<JournalContext>();
        return builder.Build();
    }
}
