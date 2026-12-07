using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Persistence.Postgres.DataProtection;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>
/// Migrates every context added to it, in order, stores the data protection keys ahead when it keeps them, then keeps the
/// application role in step with their schemas. A failure
/// stops the host with a non-zero exit code, so the services that wait on it do not start against a database in an
/// unknown state.
/// </summary>
internal sealed partial class PostgresMigrationJob : IRunOnceJob
{
    private readonly IReadOnlyList<IContextMigration> _migrations;
    private readonly ApplicationRoleSettings _settings;
    private readonly IApplicationRole _role;
    private readonly IReadOnlyList<DataProtectionKeyStock> _keys;
    private readonly ILogger<PostgresMigrationJob> _logger;

    public PostgresMigrationJob(
        IEnumerable<IContextMigration> migrations,
        ApplicationRoleSettings settings,
        IApplicationRole role,
        IEnumerable<DataProtectionKeyStock> keys,
        ILogger<PostgresMigrationJob> logger)
    {
        _migrations = [.. migrations];
        _settings = settings;
        _role = role;
        _keys = [.. keys];
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        // A host that migrates nothing would still exit successfully and let the services start on an empty database.
        if (_migrations.Count == 0)
        {
            throw new InvalidOperationException("No context is added to the migration job; expected at least one AddPostgresMigration<TContext>().");
        }

        var schemas = new List<string>();
        var historyTables = new List<string>();
        foreach (var migration in _migrations)
        {
            if (!historyTables.Contains(migration.HistoryTable, StringComparer.Ordinal))
            {
                historyTables.Add(migration.HistoryTable);
            }

            if (await migration.MigrateAsync(cancellationToken) is { } schema && !schemas.Contains(schema, StringComparer.Ordinal))
            {
                schemas.Add(schema);
            }

            LogMigrated(_logger, migration.Name);
        }

        // After the migrations, which make the keys table.
        foreach (var keys in _keys)
        {
            keys.Fill();
        }

        if (string.IsNullOrEmpty(_settings.Password))
        {
            LogNoRole(_logger);
            return;
        }

        await _role.EnsureAsync(_migrations[0].Database, schemas, historyTables, cancellationToken);
        var granted = string.Join(", ", schemas);
        LogRole(_logger, _settings.Name, granted);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Context} is up to date")]
    private static partial void LogMigrated(ILogger logger, string context);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No application role password is set, so no role is made; the services connect as whoever their connection strings name")]
    private static partial void LogNoRole(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "The application role {Role} may change the rows of {Schemas}, but only read the data protection keys")]
    private static partial void LogRole(ILogger logger, string? role, string schemas);
}
