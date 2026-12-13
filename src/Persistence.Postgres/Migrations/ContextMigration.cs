using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>Applies a context's migrations through its execution strategy, with a command timeout long enough to build an index.</summary>
internal sealed class ContextMigration<TContext> : IContextMigration
    where TContext : DbContext
{
    private readonly TContext _context;
    private readonly PostgresMigration _migration;

    public ContextMigration(TContext context, ContextMigrationSettings<TContext> settings)
    {
        _context = context;
        _migration = settings.Migration;
    }

    public Type Context => typeof(TContext);

    public string Name => typeof(TContext).Name;

    public DatabaseFacade Database => _context.Database;

    public string HistoryTable =>
        RelationalOptionsExtension.Extract(_context.GetService<IDbContextOptions>()).MigrationsHistoryTableName
        ?? HistoryRepository.DefaultTableName;

    public IReadOnlyList<NarrowedTable> NarrowedTables()
    {
        var model = _context.Model;
        if (_migration.ApplicationRoleRightsByEntity.Keys.FirstOrDefault(type => model.FindEntityType(type) is null) is { } stray)
        {
            throw new InvalidOperationException(
                $"PostgresMigration.ApplicationRoleRightsByEntity for {Name} names {stray.Name}, which is not an entity type of its model; "
                + $"expected one of {string.Join(", ", model.GetEntityTypes().Select(type => type.ClrType.Name).Distinct(StringComparer.Ordinal))}.");
        }

        var tables = new Dictionary<(string Schema, string Table), TableRights>();
        foreach (var type in model.GetEntityTypes())
        {
            // A table with no schema of its own is in none the role is granted.
            if (type.GetTableName() is { } table && type.GetSchema() is { } schema)
            {
                tables[(schema, table)] = tables.GetValueOrDefault((schema, table)) | RightsOf(type);
            }
        }

        return [.. tables.Where(table => table.Value != TableRights.All).Select(table => new NarrowedTable(table.Key.Schema, table.Key.Table, table.Value))];
    }

    public async Task<string?> MigrateAsync(CancellationToken cancellationToken)
    {
        await ThrowIfMigratedElsewhereAsync(cancellationToken);
        _context.Database.SetCommandTimeout(MigrationLimits.CommandTimeout);
        var strategy = _context.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(() => _context.Database.MigrateAsync(cancellationToken));
        return _context.Model.GetDefaultSchema();
    }

    /// <summary>
    /// Throws when the history table records none of the context's migrations but tables its model maps already exist:
    /// the database was migrated with the history kept elsewhere, and applying every migration from the first would fail
    /// on a table that exists, or apply the ones that make no table again.
    /// </summary>
    private async Task ThrowIfMigratedElsewhereAsync(CancellationToken cancellationToken)
    {
        if (!_context.Database.GetMigrations().Any() || (await _context.Database.GetAppliedMigrationsAsync(cancellationToken)).Any())
        {
            return;
        }

        string[] tables =
        [
            .. _context.Model.GetEntityTypes()
                .Select(type => type.GetTableName() is not { } table ? null
                    : type.GetSchema() is { } schema ? $"{QuotedName(schema)}.{QuotedName(table)}"
                    : QuotedName(table))
                .OfType<string>()
                .Distinct(StringComparer.Ordinal),
        ];
        if (tables.Length == 0)
        {
            return;
        }

        // The array is only read, and it must stay a string[]: EF Core maps the parameter by its type, and has no mapping for
        // an object[].
        // ReSharper disable once CoVariantArrayConversion
        var existing = await _context.Database
            .SqlQuery<string>($"SELECT t.name AS \"Value\" FROM unnest({tables}) AS t(name) WHERE to_regclass(t.name) IS NOT NULL")
            .ToListAsync(cancellationToken);
        if (existing.Count > 0)
        {
            throw new InvalidOperationException(
                $"{Name} has no migration recorded in its history table {HistoryTable}, but its tables {string.Join(", ", existing)} " +
                "already exist, so its migrations would be applied again from the first. The database was migrated with the " +
                "history somewhere else: set PostgresContext.HistorySchema and HistoryTable to where it is, such as " +
                "HistorySchema = \"public\" for a database migrated before Persistence.Postgres 0.3.0 kept each context's " +
                "history in its own schema.");
        }
    }

    // An owned or derived type's rows are its owner's or base type's, often in the same table, so it would otherwise widen
    // what was narrowed there. The package's own stores, such as the outbox and the sessions, need every right they have.
    private TableRights RightsOf(IEntityType type) =>
        _migration.ApplicationRoleRightsByEntity.TryGetValue(type.ClrType, out var rights) ? rights
        : type.FindOwnership() is { } ownership ? RightsOf(ownership.PrincipalEntityType)
        : type.BaseType is { } baseType ? RightsOf(baseType)
        : type.ClrType.Assembly == typeof(PostgresMigration).Assembly ? TableRights.All
        : _migration.ApplicationRoleRights;

    private static string QuotedName(string name) => $"\"{name.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
}

/// <summary>What bounds a migration, whichever context it is for.</summary>
/// <remarks>Static because it holds only constants, and outside the generic type so there is one of each, not one per context.</remarks>
file static class MigrationLimits
{
    /// <summary>How long one command of a migration may take.</summary>
    /// <remarks>A migration may build an index over a large table, which takes minutes on a small server, past a query's 30 seconds.</remarks>
    public static readonly TimeSpan CommandTimeout = TimeSpan.FromMinutes(10);
}
