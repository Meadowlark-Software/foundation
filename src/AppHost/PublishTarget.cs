using Aspire.Hosting.ApplicationModel;

namespace Meadowlark.Foundation.AppHost;

// Static because it holds only a pure function of the model. Public so that a package publishing to a particular
// environment, such as Meadowlark.Foundation.AppHost.Azure, finds it as this package does.

/// <summary>Provides a method that finds the compute environment a resource is published to.</summary>
public static class PublishTarget
{
    /// <summary>Gets the compute environment that <paramref name="resource"/> is published to.</summary>
    /// <param name="resource">The resource to find the environment of.</param>
    /// <param name="resources">The app host's resources.</param>
    /// <returns>
    /// The environment the resource is bound to with <c>WithComputeEnvironment</c>, or else the app host's only compute
    /// environment; <see langword="null"/> if there is none, or there are several and the resource is bound to none.
    /// </returns>
    public static IComputeEnvironmentResource? EnvironmentOf(IResource resource, IEnumerable<IResource> resources) =>
        resource.GetComputeEnvironment()
        ?? (resources.OfType<IComputeEnvironmentResource>().Take(2).ToList() is [var only] ? only : null);
}
