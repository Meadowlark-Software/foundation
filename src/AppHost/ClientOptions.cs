namespace Meadowlark.Foundation.AppHost;

/// <summary>Represents options that override the defaults of <c>WithClient</c>.</summary>
public sealed record ClientOptions
{
    /// <summary>
    /// Gets the <c>package.json</c> script that starts the client's development server when the app host runs. The default
    /// is <c>start</c>.
    /// </summary>
    /// <remarks>When the app host publishes, no script runs: the image builds the client with its <c>build</c> script.</remarks>
    public string RunScript { get; init; } = "start";

    /// <summary>
    /// Gets the port the development server is reached on when the app host runs, such as 4200. The default is
    /// <see langword="null"/>, which uses any free port.
    /// </summary>
    /// <remarks>Aspire listens on this port and forwards requests to the port it gives the server in <c>PORT</c>.</remarks>
    public int? DevServerPort { get; init; }

    /// <summary>
    /// Gets a value indicating whether the development server starts only after the service is running, when the app host
    /// runs. The default is <see langword="true"/>.
    /// </summary>
    /// <remarks>
    /// Set it to <see langword="false"/> to start the server beside the service, for a server that needs nothing from the
    /// service to start, so it is not held up by the service's database and migrations.
    /// </remarks>
    public bool WaitsForService { get; init; } = true;

    /// <summary>
    /// Gets the Dockerfile that builds the client when the app host publishes, relative to the app host's directory, in place
    /// of the one Aspire writes. The default is <see langword="null"/>.
    /// </summary>
    /// <remarks>
    /// Use it for a client whose build needs more than its own directory, such as another workspace of the same npm project.
    /// Its last stage must leave the build under <c>/app</c>, as Aspire's does.
    /// </remarks>
    public string? PublishDockerfile { get; init; }

    /// <summary>
    /// Gets the directory <see cref="PublishDockerfile"/> builds from, relative to the app host's directory. The default is
    /// <see langword="null"/>, which uses the client's directory. Ignored without <see cref="PublishDockerfile"/>.
    /// </summary>
    public string? PublishContext { get; init; }
}
