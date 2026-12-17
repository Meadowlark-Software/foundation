using Meadowlark.Foundation.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>Represents the settings for one <c>DbContext</c> that uses Postgres.</summary>
/// <remarks>Pass them when the context is registered, or read them from a configuration section with <c>SettingsReader</c>.</remarks>
public sealed record PostgresContext : ICheckedSettings
{
    /// <summary>Gets the name of the connection string, read from <c>ConnectionStrings:&lt;name&gt;</c>. It is required.</summary>
    public string ConnectionStringName { get; init; } = "";

    /// <summary>Gets the name of the assembly that holds the migrations, if not the context's own. Only the migration host uses it.</summary>
    public string? MigrationsAssembly { get; init; }

    /// <summary>
    /// Gets the schema of the migrations history table. The default, <see langword="null"/>, uses the model's
    /// <c>HasDefaultSchema</c>, or the first schema of the search path if the model has none.
    /// </summary>
    /// <remarks>
    /// Moving the table on a database already migrated makes EF apply every migration again. A database migrated with the
    /// history in <c>public</c>, where EF puts it, keeps it there with <c>"public"</c>.
    /// </remarks>
    public string? HistorySchema { get; init; }

    /// <summary>Gets the name of the migrations history table. The default, <see langword="null"/>, uses EF's <c>__EFMigrationsHistory</c>.</summary>
    public string? HistoryTable { get; init; }

    /// <summary>
    /// Gets a value indicating whether tables, columns, keys, and indexes get snake_case names. The default is
    /// <see langword="true"/>.
    /// </summary>
    /// <remarks>
    /// When <see langword="false"/>, they get EF's names, such as <c>OrderLines</c>. Changing it for a database already
    /// migrated renames everything in the next migration.
    /// </remarks>
    public bool SnakeCaseNames { get; init; } = true;

    /// <summary>
    /// Gets a value indicating whether the database gets the <c>postgres-</c> readiness check. The default is
    /// <see langword="true"/>.
    /// </summary>
    /// <remarks>
    /// Turn it off when another check of the same database is registered, such as the one Aspire's Npgsql integration
    /// adds. A database shared by several contexts is checked if any of them leaves it on.
    /// </remarks>
    public bool ReadinessCheck { get; init; } = true;

    /// <inheritdoc/>
    public void Check(SettingsCheck check) => check.Require(
        !string.IsNullOrWhiteSpace(ConnectionStringName),
        nameof(ConnectionStringName),
        "the name of a connection string, such as \"app\"; it is empty");
}
