using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>Applies a context's migrations through its execution strategy, with a command timeout long enough to build an index.</summary>
internal sealed class ContextMigration<TContext> : IContextMigration
    where TContext : DbContext
{
    /// <summary>How long one command of a migration may take.</summary>
    /// <remarks>A migration may build an index over a large table, which takes minutes on a small server, past a query's 30 seconds.</remarks>
    internal static readonly TimeSpan CommandTimeout = TimeSpan.FromMinutes(10);

    private readonly TContext _context;

    public ContextMigration(TContext context)
    {
        _context = context;
    }

    public Type Context => typeof(TContext);

    public string Name => typeof(TContext).Name;

    public DatabaseFacade Database => _context.Database;

    public string HistoryTable =>
        RelationalOptionsExtension.Extract(_context.GetService<IDbContextOptions>()).MigrationsHistoryTableName
        ?? HistoryRepository.DefaultTableName;

    public async Task<string?> MigrateAsync(CancellationToken cancellationToken)
    {
        await ThrowIfMigratedElsewhereAsync(cancellationToken);
        _context.Database.SetCommandTimeout(CommandTimeout);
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

    private static string QuotedName(string name) => $"\"{name.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
}
