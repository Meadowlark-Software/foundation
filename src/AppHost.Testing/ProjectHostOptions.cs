using Aspire.Hosting;

namespace Meadowlark.Foundation.AppHost.Testing;

/// <summary>Represents options for how <c>ProjectHost.BuildAsync</c> reads a resource's environment and builds its host.</summary>
public sealed record ProjectHostOptions
{
    /// <summary>
    /// Gets the operation to read the environment for: <see cref="DistributedApplicationOperation.Publish"/> for what a
    /// deployment gives the resource, or <see cref="DistributedApplicationOperation.Run"/> for what a running app host
    /// gives it. The default is <see cref="DistributedApplicationOperation.Publish"/>.
    /// </summary>
    /// <remarks>
    /// Build the app host's model in the same operation, so its <c>IsPublishMode</c> branches match. When publishing,
    /// each value a deployment resolves is an expression, such as <c>{orders-db.connectionString}</c>, so nothing needs
    /// to be running. When running, every endpoint the values name must be allocated, so the app host must have
    /// started. The test process then reads the real values, including secrets such as generated passwords.
    /// </remarks>
    public DistributedApplicationOperation Operation { get; init; } = DistributedApplicationOperation.Publish;

    /// <summary>
    /// Gets values that replace the ones the app host gives, keyed by environment variable, such as
    /// <c>ConnectionStrings__orders-db</c>.
    /// </summary>
    /// <remarks>
    /// Use it for a value that the host reads while it is built and that is an expression until deployed. Each key must
    /// be a variable the app host gives, matched case-insensitively.
    /// </remarks>
    public IReadOnlyDictionary<string, string> Values { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    /// Gets values that the deployment sets and the app host does not, keyed by environment variable, such as
    /// <c>SignIn__OpenId__ClientId</c>.
    /// </summary>
    /// <remarks>
    /// Use it for a value set by hand where the service is deployed. A key must not be a variable the app host gives,
    /// matched case-insensitively, so a value the app host starts to give is removed from here.
    /// </remarks>
    public IReadOnlyDictionary<string, string> DeploymentValues { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    /// Gets the arguments <c>ProjectHost.BuildPublishedAsync</c> gives the app host, after those that publish it, such as
    /// <c>--Deploy:Target=azure</c>. The default is none.
    /// </summary>
    /// <remarks><c>ProjectHost.BuildAsync</c> does not use them, because its app host is already built.</remarks>
    public IReadOnlyList<string> AppHostArguments { get; init; } = [];

    /// <summary>
    /// Gets the time allowed to read the environment, and then the time allowed for the host's entry point to build its
    /// host. The default is 30 seconds each.
    /// </summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);
}
