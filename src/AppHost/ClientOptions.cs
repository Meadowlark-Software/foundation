namespace Meadowlark.Foundation.AppHost;

/// <summary>Where a service's client departs from what <c>WithClient</c> gives by default.</summary>
public sealed record ClientOptions
{
    /// <summary>
    /// The <c>package.json</c> script that starts the client's development server when the app host runs; <c>start</c>
    /// unless set. Published, no script runs: the image only builds the client, with its <c>build</c> script.
    /// </summary>
    public string RunScript { get; init; } = "start";

    /// <summary>
    /// The port the development server is reached on when the app host runs, such as 4200; any free port unless set.
    /// Aspire listens there and passes requests on to the port it gives the server in <c>PORT</c>.
    /// </summary>
    public int? DevServerPort { get; init; }

    /// <summary>
    /// Whether the development server starts only once the service is running, when the app host runs; true unless set.
    /// False starts it beside the service, for a server that needs nothing from it to start, such as one that renders
    /// pages from files of its own and asks the API only as a page does, so it is not held up by the service's database
    /// and migrations.
    /// </summary>
    public bool WaitsForService { get; init; } = true;

    /// <summary>
    /// The Dockerfile that builds the client when published, relative to the app host's directory, in place of the one
    /// Aspire writes; none unless set. For a client whose build needs more than its own directory, such as another
    /// workspace of the same npm project. Its last stage must leave the build under <c>/app</c>, as Aspire's does.
    /// </summary>
    public string? PublishDockerfile { get; init; }

    /// <summary>
    /// The directory <see cref="PublishDockerfile"/> builds from, relative to the app host's directory; the client's
    /// own directory unless set. Ignored without <see cref="PublishDockerfile"/>.
    /// </summary>
    public string? PublishContext { get; init; }
}
