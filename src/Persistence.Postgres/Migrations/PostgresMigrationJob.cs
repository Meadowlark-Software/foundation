using Meadowlark.Foundation.Jobs;
using Meadowlark.Foundation.DataProtection;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>
/// Provides the run-once job that migrates each context in order, adds development data, stores data protection keys,
/// updates the application role, and checks that the role can sign in.
/// </summary>
/// <remarks>A failure stops the host with a nonzero exit code, so services that wait on it do not start.</remarks>
internal sealed partial class PostgresMigrationJob : IRunOnceJob
{
    private readonly IReadOnlyList<IContextMigration> _migrations;
    private readonly ApplicationRoleSettings _settings;
    private readonly IApplicationRole _role;
    private readonly IReadOnlyList<IDataProtectionKeyStock> _keys;
    private readonly IReadOnlyList<IDevelopmentSeed> _seeds;
    private readonly ILogger<PostgresMigrationJob> _logger;

    public PostgresMigrationJob(
        IEnumerable<IContextMigration> migrations,
        ApplicationRoleSettings settings,
        IApplicationRole role,
        IEnumerable<IDataProtectionKeyStock> keys,
        IEnumerable<IDevelopmentSeed> seeds,
        ILogger<PostgresMigrationJob> logger)
    {
        _migrations = [.. migrations];
        _settings = settings;
        _role = role;
        _keys = [.. keys];
        _seeds = [.. seeds];
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        // A host that migrates nothing would still exit successfully and let the services start on an empty database.
        if (_migrations.Count == 0)
        {
            throw new InvalidOperationException("No context is added to the migration job. Add at least one with AddPostgresMigration<TContext>().");
        }

        // Before migrating, so a mistake in registration changes nothing.
        if (_seeds.FirstOrDefault(seed => !_migrations.Any(migration => migration.Context == seed.Context)) is { } stray)
        {
            throw new InvalidOperationException(
                $"{stray.Name} is development data for {stray.Context.Name}, which the migration job does not migrate. Call AddPostgresMigration<{stray.Context.Name}>().");
        }

        // Read from the models before migrating, so an entity type that is not in one changes nothing.
        var narrowedTables = _migrations.SelectMany(migration => migration.NarrowedTables()).ToList();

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

        foreach (var seed in _seeds)
        {
            await seed.SeedAsync(cancellationToken);
            LogSeeded(_logger, seed.Context.Name, seed.Name);
        }

        // After the migrations, which create the keys table.
        foreach (var keys in _keys)
        {
            keys.Fill();
        }

        if (string.IsNullOrEmpty(_settings.Password))
        {
            LogNoRole(_logger);
            return;
        }

        await _role.EnsureAsync(_migrations[0].Database, schemas, historyTables, narrowedTables, cancellationToken);
        var granted = string.Join(", ", schemas);
        LogRole(_logger, _settings.Name, granted);
        foreach (var table in narrowedTables)
        {
            LogNarrowed(_logger, _settings.Name, table.Schema, table.Table, table.Rights);
        }

        // A role that cannot sign in would otherwise pass the deploy and fail only when the services start.
        await _role.SignInAsync(_migrations[0].Database, cancellationToken);
        LogSignedIn(_logger, _settings.Name);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Context} is up to date.")]
    private static partial void LogMigrated(ILogger logger, string context);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Context} has the development data of {Data}.")]
    private static partial void LogSeeded(ILogger logger, string context, string data);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No application role password is set, so no role is created. The services connect as the role their connection strings name.")]
    private static partial void LogNoRole(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "The application role {Role} can change the rows of {Schemas}, but can only read the migrations history and data protection keys.")]
    private static partial void LogRole(ILogger logger, string? role, string schemas);

    [LoggerMessage(Level = LogLevel.Information, Message = "The application role {Role} has only these rights on {Schema}.{Table}: {Rights}.")]
    private static partial void LogNarrowed(ILogger logger, string? role, string schema, string table, TableRights rights);

    [LoggerMessage(Level = LogLevel.Information, Message = "The application role {Role} can sign in.")]
    private static partial void LogSignedIn(ILogger logger, string? role);
}
