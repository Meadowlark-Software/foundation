namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>
/// Represents names that override the ones <c>AddAzureServiceDatabase</c> derives from the service's name for the Azure
/// resources it publishes.
/// </summary>
/// <remarks>
/// <para>
/// Use it for a service database that already exists under other names: name each resource as it is, so the deployment
/// changes it rather than adding an empty one beside it. Azure names each resource from its Aspire name, such as
/// <c>postgres-&lt;suffix&gt;</c> for a server named <c>postgres</c>.
/// </para>
/// <para>
/// The names apply only when the app host publishes. The database on the server is always named for the service, and its
/// connection string is always <c>ConnectionStrings__&lt;name&gt;-db</c>.
/// </para>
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
