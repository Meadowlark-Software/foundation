namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>
/// Represents names that override the ones <c>AddAzureServiceDatabase</c> derives from the service's name for the Azure
/// resources it publishes.
/// </summary>
/// <remarks>
/// <para>
/// Use these names to take over a service database already deployed under other names. Give each resource its existing
/// Aspire name, so that the deployment changes it instead of adding an empty one beside it. Azure names each resource
/// from its Aspire name, such as <c>postgres-&lt;suffix&gt;</c> for a server named <c>postgres</c>.
/// </para>
/// <para>
/// The names apply only when the app host publishes. The database on the server is always named for the service, and its
/// connection string is always <c>ConnectionStrings__&lt;name&gt;-db</c>.
/// </para>
/// <para>
/// Before the first deployment that takes over a database, do the following:
/// </para>
/// <list type="bullet">
/// <item><description>
/// Set the server's current settings, such as its size, storage, and version, with <c>ConfigureInfrastructure</c> on
/// <see cref="AzureServiceDatabase.Server"/>. Otherwise, the deployment changes them to Aspire's defaults.
/// </description></item>
/// <item><description>
/// Have the services read <c>ConnectionStrings__&lt;name&gt;-db</c>. Aspire adds its secret to the vault and leaves the
/// old one there.
/// </description></item>
/// <item><description>
/// Add every context the services use to the migration job. On its first run, the job creates the application role and
/// grants it access to rows, but not tables, in the schemas of the contexts it migrates.
/// </description></item>
/// <item><description>
/// Move any table change that a service makes at run time, such as adding a partition, into a migration. The job
/// refuses a role that owns tables.
/// </description></item>
/// <item><description>
/// Keep each context's migration history where it is, with <c>PostgresContext</c>'s <c>HistoryTable</c>,
/// <c>HistorySchema</c>, and <c>SnakeCaseNames</c>.
/// </description></item>
/// </list>
/// </remarks>
public sealed record AzureServiceDatabaseNames
{
    /// <summary>
    /// Gets the flexible server's name. The default is <see langword="null"/>, which uses <c>&lt;name&gt;-postgres</c>.
    /// </summary>
    /// <remarks>
    /// Aspire names the administrator's login and password parameters <c>&lt;server&gt;-username</c> and
    /// <c>&lt;server&gt;-password</c>, so keeping the server's name also keeps the deployment's saved administrator.
    /// </remarks>
    public string? Server { get; init; }

    /// <summary>
    /// Gets the name of the Key Vault that holds the administrator's connection string. The default is
    /// <see langword="null"/>, which uses <c>&lt;name&gt;-postgres-kv</c>.
    /// </summary>
    public string? Vault { get; init; }

    /// <summary>Gets the migration job's name. The default is <see langword="null"/>, which uses <c>&lt;name&gt;-migrations</c>.</summary>
    public string? Migrations { get; init; }
}
