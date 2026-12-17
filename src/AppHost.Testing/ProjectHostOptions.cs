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
    /// Build the app host's model in the same operation, so its <c>IsPublishMode</c> branches match. When publishing, each
    /// value a deployment resolves is an expression, such as <c>{orders-db.connectionString}</c>, so nothing needs to be
    /// running. When running, every endpoint the values name must be allocated, so the app host must have started, and the
    /// values are the real ones, including secrets such as generated passwords, read into the test process.
    /// </remarks>
    public DistributedApplicationOperation Operation { get; init; } = DistributedApplicationOperation.Publish;

    /// <summary>
    /// Gets values that replace the ones the app host gives, keyed by environment variable, such as
    /// <c>ConnectionStrings__orders-db</c>.
    /// </summary>
    /// <remarks>
    /// Use it for a value the host reads while it is built and that is an expression until deployed. Only a variable the
    /// app host gives can be named, matched case-insensitively, so the host is never given a key a deployment does not give.
    /// </remarks>
    public IReadOnlyDictionary<string, string> Values { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    /// Gets the time allowed to read the environment, and then the time allowed for the host's entry point to build its
    /// host. The default is 30 seconds each.
    /// </summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);
}
