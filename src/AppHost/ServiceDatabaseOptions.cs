namespace Meadowlark.Foundation.AppHost;

/// <summary>Where a service's database departs from what <c>AddServiceDatabase</c> gives by default.</summary>
public sealed record ServiceDatabaseOptions
{
    /// <summary>
    /// The role the services connect as, which the migration job creates and keeps in step; null gives the service's
    /// name, with each hyphen an underscore, followed by <c>_app</c>, such as <c>orders_app</c>. Lowercase letters,
    /// digits and underscores, starting with a letter. Renaming it on a database already migrated leaves the old role
    /// behind, with its grants.
    /// </summary>
    public string? ApplicationRole { get; init; }

    /// <summary>
    /// Whether the server keeps its data in a volume, on by default, so it survives a restart of the app host. Turned
    /// off, each run starts from an empty database.
    /// </summary>
    public bool DataVolume { get; init; } = true;
}
