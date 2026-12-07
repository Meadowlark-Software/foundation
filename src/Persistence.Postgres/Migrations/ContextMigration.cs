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
        _context.Database.SetCommandTimeout(CommandTimeout);
        var strategy = _context.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(() => _context.Database.MigrateAsync(cancellationToken));
        return _context.Model.GetDefaultSchema();
    }
}
