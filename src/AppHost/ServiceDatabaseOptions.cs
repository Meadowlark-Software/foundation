namespace Meadowlark.Foundation.AppHost;

/// <summary>Represents options that override the defaults of <c>AddServiceDatabase</c>.</summary>
public sealed record ServiceDatabaseOptions
{
    /// <summary>
    /// Gets the role the services connect as, which the migration job creates and updates. The default is
    /// <see langword="null"/>, which uses the service's name with each hyphen replaced by an underscore, followed by
    /// <c>_app</c>, such as <c>orders_app</c>.
    /// </summary>
    /// <remarks>
    /// The role contains lowercase letters, digits, and underscores, and starts with a letter. Changing it on a
    /// database that is already migrated leaves the old role and its grants in place.
    /// </remarks>
    public string? ApplicationRole { get; init; }

    /// <summary>
    /// Gets a value indicating whether the server keeps its data in a volume, so it survives a restart of the app host. The
    /// default is <see langword="true"/>.
    /// </summary>
    /// <remarks>When <see langword="false"/>, each run starts from an empty database.</remarks>
    public bool DataVolume { get; init; } = true;
}
