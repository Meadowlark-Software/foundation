using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Persistence.Postgres.Migrations;
using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>Represents the settings for one <c>DbContext</c> that uses Postgres.</summary>
/// <remarks>
/// Pass them when the context is registered, read the <c>Persistence</c> section with <see cref="FromConfiguration"/>, or read
/// another section with <c>SettingsReader</c>.
/// </remarks>
public sealed record PostgresContext : ICheckedSettings
{
    /// <summary>The name of the configuration section <see cref="FromConfiguration"/> reads, which also holds the application role.</summary>
    internal const string SectionName = "Persistence";

    /// <summary>Gets the name of the connection string, read from <c>ConnectionStrings:&lt;name&gt;</c>. It is required.</summary>
    public string ConnectionStringName { get; init; } = "";

    /// <summary>
    /// Gets the name of the assembly that holds the migrations. The default, <see langword="null"/>, uses the context's own
    /// assembly.
    /// </summary>
    /// <remarks>Only the migration host uses it.</remarks>
    public string? MigrationsAssembly { get; init; }

    /// <summary>
    /// Gets the schema of the migrations history table. The default, <see langword="null"/>, uses the model's
    /// <c>HasDefaultSchema</c>, or the first schema of the search path if the model has none.
    /// </summary>
    /// <remarks>
    /// Changing it for a database already migrated, without moving the table, makes EF look for the history in the wrong
    /// place and apply every migration again. For a database whose history is in <c>public</c>, where EF puts it by
    /// default, set it to <c>"public"</c>.
    /// </remarks>
    public string? HistorySchema { get; init; }

    /// <summary>Gets the name of the migrations history table. The default, <see langword="null"/>, uses EF's <c>__EFMigrationsHistory</c>.</summary>
    public string? HistoryTable { get; init; }

    /// <summary>
    /// Gets a value indicating whether tables, columns, keys, and indexes get snake_case names. The default is
    /// <see langword="true"/>.
    /// </summary>
    /// <remarks>
    /// When <see langword="false"/>, they get EF's names, such as <c>OrderLines</c>. If you change it for a database already
    /// migrated, the next migration renames everything.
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

    /// <summary>Creates a <see cref="PostgresContext"/> from the <c>Persistence</c> configuration section.</summary>
    /// <param name="configuration">The configuration to read.</param>
    /// <returns>
    /// The settings with <see cref="ConnectionStringName"/> and <see cref="MigrationsAssembly"/> from the section, and every
    /// other setting at its default. To change the others, use <c>with</c> on the result.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// <c>ConnectionStringName</c> is missing or empty, or the section has a key other than <c>ConnectionStringName</c>,
    /// <c>MigrationsAssembly</c>, <c>ApplicationRole:Name</c>, and <c>ApplicationRole:Password</c>. The message names each
    /// problem by its configuration key.
    /// </exception>
    /// <remarks>
    /// An empty <c>MigrationsAssembly</c> counts as not set. The <c>ApplicationRole</c> keys are accepted but not read,
    /// because only the migration job uses them.
    /// </remarks>
    public static PostgresContext FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        var context = new PostgresContext
        {
            ConnectionStringName = section[nameof(ConnectionStringName)] ?? "",
            MigrationsAssembly = section[nameof(MigrationsAssembly)] is { Length: > 0 } assembly ? assembly : null,
        };
        SettingsCheck.ThrowIfAny(new SettingsCheck(SectionName).RejectUnknownKeys(configuration, typeof(PersistenceSection)).Validate(context));
        return context;
    }

    /// <inheritdoc/>
    public void Check(SettingsCheck check) => check.Require(
        !string.IsNullOrWhiteSpace(ConnectionStringName),
        nameof(ConnectionStringName),
        "the name of a connection string, such as \"app\"; it is empty");

    /// <summary>Represents the keys of the <c>Persistence</c> section, for the check of unknown keys. It is never created.</summary>
    /// <remarks>The values are read one by one instead of bound, so the role's password is never copied into the settings.</remarks>
    private sealed class PersistenceSection
    {
        public string? ConnectionStringName { get; init; }

        public string? MigrationsAssembly { get; init; }

        public ApplicationRoleSettings? ApplicationRole { get; init; }
    }
}
