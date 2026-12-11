using Meadowlark.Foundation.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>
/// How one <c>DbContext</c> uses Postgres, given when it is registered, in code or read from a configuration section
/// with <c>SettingsReader</c>.
/// </summary>
public sealed record PostgresContext : ICheckedSettings
{
    /// <summary>
    /// The name of its connection string, read from <c>ConnectionStrings:&lt;name&gt;</c>, as Aspire sets it; it must be
    /// set.
    /// </summary>
    public string ConnectionStringName { get; init; } = "";

    /// <summary>The assembly holding its migrations, when that is not the context's own; only the migration host needs it.</summary>
    public string? MigrationsAssembly { get; init; }

    /// <summary>
    /// The schema of its migrations history table; null puts it in the schema the model's <c>HasDefaultSchema</c> sets, so
    /// each context's history stays apart from the others', or, for a model with none, leaves it unqualified, in the first
    /// schema of the search path. Changing where the table is on a database already migrated makes EF apply every
    /// migration again: a database migrated with the history in <c>public</c>, as EF puts it, keeps it there with
    /// <c>"public"</c>.
    /// </summary>
    public string? HistorySchema { get; init; }

    /// <summary>The name of its migrations history table; null keeps EF's <c>__EFMigrationsHistory</c>.</summary>
    public string? HistoryTable { get; init; }

    /// <summary>
    /// Whether tables, columns, keys and indexes get snake_case names, on by default. Turned off, they get EF's names,
    /// such as <c>OrderLines</c> and <c>PlacedAt</c>. Changing it for a database already migrated renames everything in
    /// the next migration.
    /// </summary>
    public bool SnakeCaseNames { get; init; } = true;

    /// <summary>
    /// Whether its database gets the <c>postgres-</c> readiness check, on by default. Turn it off when another check of
    /// the same database is registered, such as the one Aspire's Npgsql integration adds. A database shared by several
    /// contexts is checked when any of them leaves it on.
    /// </summary>
    public bool ReadinessCheck { get; init; } = true;

    /// <inheritdoc/>
    public void Check(SettingsCheck check) => check.Require(
        !string.IsNullOrWhiteSpace(ConnectionStringName),
        nameof(ConnectionStringName),
        "the name of a connection string, such as \"app\"; it is empty");
}
