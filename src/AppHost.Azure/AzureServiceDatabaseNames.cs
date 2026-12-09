namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>
/// The names <c>AddAzureServiceDatabase</c> gives the Azure resources it publishes, where they depart from the names it
/// makes from the service's name: for a service database that already exists under other names, which must be named as
/// it is so the deploy changes it rather than adding an empty one beside it. Each null keeps the default. They apply
/// only published; run here, the resources are named as <c>AddServiceDatabase</c> names them.
/// </summary>
/// <remarks>
/// Azure names each resource from its Aspire name, such as <c>postgres-&lt;suffix&gt;</c> for a server named
/// <c>postgres</c>, so the Aspire name decides which resource a deploy changes. The database on the server is always
/// called by the service's name, and its connection string is always <c>ConnectionStrings__&lt;name&gt;-db</c>, the same
/// run here as published.
/// </remarks>
public sealed record AzureServiceDatabaseNames
{
    /// <summary>
    /// The flexible server; null gives <c>&lt;name&gt;-postgres</c>. Aspire names the administrator's login and password
    /// parameters after it, <c>&lt;server&gt;-username</c> and <c>&lt;server&gt;-password</c>, so naming the server as it
    /// is also keeps the deployment's saved administrator.
    /// </summary>
    public string? Server { get; init; }

    /// <summary>The Key Vault that holds the administrator's connection string; null gives <c>&lt;name&gt;-postgres-kv</c>.</summary>
    public string? Vault { get; init; }

    /// <summary>The migration job; null gives <c>&lt;name&gt;-migrations</c>.</summary>
    public string? Migrations { get; init; }
}
