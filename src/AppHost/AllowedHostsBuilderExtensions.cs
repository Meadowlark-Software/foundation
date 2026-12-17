using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;

namespace Meadowlark.Foundation.AppHost;

// Static because extension methods must be.

/// <summary>Provides extension methods that set the host names a published service answers for.</summary>
public static class AllowedHostsBuilderExtensions
{
    internal const string AllowedHostsVariable = "AllowedHosts";

    /// <summary>
    /// Sets <c>AllowedHosts</c> to <paramref name="hosts"/>, separated by <c>;</c>, when the app host publishes. When the
    /// app host runs, does nothing.
    /// </summary>
    /// <typeparam name="T">The service's resource type, such as a .NET project.</typeparam>
    /// <param name="service">The service, which calls <c>AddWebDefaults</c>.</param>
    /// <param name="hosts">
    /// The host names the service is reached by, each one name or several separated by <c>;</c>, such as
    /// <c>ReferenceExpression.Create($"{siteHost}")</c> for a parameter or <c>ReferenceExpression.Create($"orders.example.com")</c>.
    /// </param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="hosts"/> is empty.</exception>
    /// <remarks>
    /// <c>Meadowlark.Foundation.Web</c> refuses to start outside Development when <c>AllowedHosts</c> is <c>*</c>,
    /// <c>0.0.0.0</c> or <c>[::]</c>, or is unset.
    /// On Azure Container Apps, <c>WithAzureAllowedHosts</c> in <c>Meadowlark.Foundation.AppHost.Azure</c> adds the name
    /// Azure gives the service. A later setting of <c>AllowedHosts</c> replaces this one.
    /// </remarks>
    public static IResourceBuilder<T> WithAllowedHosts<T>(this IResourceBuilder<T> service, params ReferenceExpression[] hosts)
        where T : IResourceWithEnvironment
    {
        if (hosts.Length == 0)
        {
            throw new ArgumentException("WithAllowedHosts needs at least one host, or the published service would refuse to start.", nameof(hosts));
        }

        if (!service.ApplicationBuilder.ExecutionContext.IsPublishMode)
        {
            return service;
        }

        var joined = new ReferenceExpressionBuilder();
        for (var index = 0; index < hosts.Length; index++)
        {
            joined.Append($"{(index == 0 ? string.Empty : ";")}{hosts[index]}");
        }

        return service.WithEnvironment(AllowedHostsVariable, joined.Build());
    }
}
