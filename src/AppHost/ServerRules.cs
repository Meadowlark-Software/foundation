using Aspire.Hosting.Docker.Resources;
using Aspire.Hosting.Docker.Resources.ComposeNodes;

namespace Meadowlark.Foundation.AppHost;

// Static because it holds only a pure function of the Compose file.

/// <summary>Provides the rules that a site's Compose file follows on a server that several sites share.</summary>
internal static class ServerRules
{
    /// <summary>Finds what in the file breaks a rule.</summary>
    /// <returns>A sentence for each problem, in the order of the services; empty if there is none.</returns>
    public static IReadOnlyList<string> Problems(ComposeFile file, string site) =>
        [.. file.Services.SelectMany(service => ProblemsOf(service.Key, service.Value, $"{site}-"))];

    private static IEnumerable<string> ProblemsOf(string name, Service service, string prefix)
    {
        if (!name.StartsWith(prefix, StringComparison.Ordinal))
        {
            yield return $"The service '{name}' has a name that does not start with '{prefix}'.";
        }

        if (service.ContainerName is { } container && !container.StartsWith(prefix, StringComparison.Ordinal))
        {
            yield return $"The container of '{name}' has the name '{container}', which does not start with '{prefix}'.";
        }

        if (service.Ports.Count > 0)
        {
            yield return $"The service '{name}' takes the host's port '{string.Join("', '", service.Ports)}'; expected none.";
        }

        if (service.Volumes.Any(volume => volume.Source == ComposeSharedProxyBuilderExtensions.SharedSites))
        {
            yield return $"The service '{name}' mounts the shared proxy's volume, which controls every site on the server.";
        }

        if (string.IsNullOrEmpty(service.Deploy?.Resources?.Limits?.Memory))
        {
            yield return $"The service '{name}' has no memory limit. Call WithComposeMemoryLimit on it.";
        }
    }
}
