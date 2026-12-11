using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;

namespace Meadowlark.Foundation.AppHost;

/// <summary>The host names a published service answers for, wherever it is published.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class AllowedHostsBuilderExtensions
{
    internal const string AllowedHostsVariable = "AllowedHosts";

    /// <summary>
    /// Published, sets <c>AllowedHosts</c> to <paramref name="hosts"/>, separated by <c>;</c>. Run here it changes
    /// nothing, as the client's development server reaches the service by a name of its own.
    /// </summary>
    /// <remarks>
    /// <c>Meadowlark.Foundation.Web</c> refuses to start outside Development when <c>AllowedHosts</c> is <c>*</c> or
    /// unset, so every published service needs the names it is reached by. On Azure Container Apps,
    /// <c>WithAzureAllowedHosts</c> in <c>Meadowlark.Foundation.AppHost.Azure</c> adds the name Azure gives the service
    /// in front of these. A setting of <c>AllowedHosts</c> made after this one replaces it.
    /// </remarks>
    /// <typeparam name="T">The service's resource type, such as a .NET project.</typeparam>
    /// <param name="service">The service, which calls <c>AddWebDefaults</c>.</param>
    /// <param name="hosts">
    /// The names the service is reached by, each a host name or several separated by <c>;</c>:
    /// <c>ReferenceExpression.Create($"{siteHost}")</c> for a parameter, or <c>ReferenceExpression.Create($"orders.example.com")</c>.
    /// </param>
    /// <returns><paramref name="service"/>, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="hosts"/> is empty.</exception>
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
