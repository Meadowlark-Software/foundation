namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>How one <c>DbContext</c> uses Postgres, given when it is registered.</summary>
public sealed record PostgresContext
{
    /// <summary>The name of its connection string, read from <c>ConnectionStrings:&lt;name&gt;</c>, as Aspire sets it.</summary>
    public required string ConnectionStringName { get; init; }

    /// <summary>The assembly holding its migrations, when that is not the context's own; only the migration host needs it.</summary>
    public string? MigrationsAssembly { get; init; }

    /// <summary>
    /// The schema of its migrations history table, so each context's history stays apart from the others'; null keeps
    /// EF's table in the default schema. Changing it on a database already migrated makes EF apply every migration again.
    /// </summary>
    public string? HistorySchema { get; init; }

    /// <summary>The name of its migrations history table; null keeps EF's <c>__EFMigrationsHistory</c>.</summary>
    public string? HistoryTable { get; init; }

    /// <summary>
    /// Whether tables, columns, keys and indexes get snake_case names. Turning it on for a database already migrated
    /// renames everything in the next migration.
    /// </summary>
    public bool SnakeCaseNames { get; init; }

    /// <summary>
    /// Whether its database gets the <c>postgres-</c> readiness check, on by default. Turn it off when another check of
    /// the same database is registered, such as the one Aspire's Npgsql integration adds. A database shared by several
    /// contexts is checked when any of them leaves it on.
    /// </summary>
    public bool ReadinessCheck { get; init; } = true;
}
