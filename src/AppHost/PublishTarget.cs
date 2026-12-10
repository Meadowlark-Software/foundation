using Aspire.Hosting.ApplicationModel;

namespace Meadowlark.Foundation.AppHost;

/// <summary>Where a published resource goes.</summary>
/// <remarks>
/// Static because it holds only a pure function of the model. Public so that a package publishing to a particular
/// environment, such as <c>Meadowlark.Foundation.AppHost.Azure</c>, finds it as this package does.
/// </remarks>
public static class PublishTarget
{
    /// <summary>
    /// The compute environment <paramref name="resource"/> is published to: the one it is bound to with
    /// <c>WithComputeEnvironment</c>, or the app host's only compute environment, as Aspire assigns it; null when there
    /// is none, or several and it is bound to none.
    /// </summary>
    public static IComputeEnvironmentResource? EnvironmentOf(IResource resource, IEnumerable<IResource> resources) =>
        resource.GetComputeEnvironment()
        ?? (resources.OfType<IComputeEnvironmentResource>().Take(2).ToList() is [var only] ? only : null);
}
