using Aspire.Hosting;

namespace Meadowlark.Foundation.AppHost.Testing;

/// <summary>How <c>ProjectHost.BuildAsync</c> reads a resource's environment and builds its host.</summary>
public sealed record ProjectHostOptions
{
    /// <summary>
    /// Whether the environment is the one a deployment gives the resource, <see cref="DistributedApplicationOperation.Publish"/>,
    /// the default, or the one a running app host gives it, <see cref="DistributedApplicationOperation.Run"/>. Build the
    /// app host's model in the same operation, so the branches it takes on <c>IsPublishMode</c> are those of the
    /// deployment. Published, each value that a deployment resolves is the expression it resolves, such as
    /// <c>{orders-db.connectionString}</c>, so nothing needs to be running. Run, every endpoint the values name must be
    /// allocated, so the app host must have been started, and the values are the real ones, secrets such as generated
    /// passwords among them, read into the test process.
    /// </summary>
    public DistributedApplicationOperation Operation { get; init; } = DistributedApplicationOperation.Publish;

    /// <summary>
    /// Values to give in place of those the app host gives, by environment variable, such as
    /// <c>ConnectionStrings__orders-db</c>, for a value the host reads as it is built and that is an expression until
    /// deployed. Only a variable the app host gives may be named, matched whatever its case, as configuration matches
    /// keys, so the host is never given a key the app host does not give it.
    /// </summary>
    public IReadOnlyDictionary<string, string> Values { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    /// How long reading the environment may take, and then how long the host's entry point has to build its host; 30
    /// seconds each unless set.
    /// </summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);
}
