using System.Text.RegularExpressions;
using Aspire.Hosting.Docker.Resources;
using Aspire.Hosting.Docker.Resources.ComposeNodes;
using YamlDotNet.RepresentationModel;

namespace Meadowlark.Foundation.AppHost;

// Static because it holds only a pure function of the Compose file.

/// <summary>
/// Provides the rules that a site's Compose file follows on a server that several sites share. They are those of the
/// server's own check, which also knows what each setting holds.
/// </summary>
internal static partial class ServerRules
{
    private const string PortSetting = "HTTP_PORTS";

    private static readonly string[] FileKeys = ["name", "services", "networks", "volumes"];
    private static readonly string[] DeployKeys = ["resources", "placement"];

    // Anything else, such as a privileged container or the host's network, could reach past the site. Ports have a rule of
    // their own.
    private static readonly string[] ServiceKeys =
    [
        "image", "container_name", "command", "entrypoint", "environment", "expose", "volumes", "networks", "depends_on", "restart", "deploy",
        "healthcheck", "logging", "profiles", "ports",
    ];

    /// <summary>Finds what in the file breaks a rule.</summary>
    /// <returns>A sentence for each problem, those of the services in their order; empty if there is none.</returns>
    public static IReadOnlyList<string> Problems(ComposeFile file, string site)
    {
        // The keys are read from the file as it is written, so that one that Aspire adds later is not missed.
        var written = Read(file);
        return
        [
            .. ProblemsOfFile(file, written, site),
            .. ProblemsOfKind("networks", written, usualDriver: "bridge", shared: ComposeSharedProxyBuilderExtensions.SharedSites),
            .. ProblemsOfKind("volumes", written, usualDriver: "local", shared: null),
            .. file.Services.SelectMany(service => ProblemsOf(service.Key, service.Value, written.Map("services").Map(service.Key), site)),
            .. ProblemsForProxy(file, site),
        ];
    }

    private static IEnumerable<string> ProblemsOfFile(ComposeFile file, YamlMappingNode written, string site)
    {
        if (written.KeysExcept(FileKeys) is { Length: > 0 } others)
        {
            yield return $"The file sets {Quoted(others)}; expected only {Quoted(FileKeys)}.";
        }

        if (!string.IsNullOrEmpty(file.Name) && file.Name != site)
        {
            yield return $"The file names its project '{file.Name}'; expected '{site}', or no name.";
        }
    }

    // Compose puts the project's name before the name of a network or volume, unless a setting says that it is another's.
    private static IEnumerable<string> ProblemsOfKind(string kind, YamlMappingNode written, string usualDriver, string? shared)
    {
        foreach (var name in written.Map(kind).KeysExcept(shared ?? ""))
        {
            var one = written.Map(kind).Map(name);
            if (one.KeysExcept("driver").Where(key => key != "external" || one.Text(key) != "false").ToArray() is { Length: > 0 } others)
            {
                yield return $"'{name}' in '{kind}' sets {Quoted(others)}, so it is not the site's own.";
            }

            if (one.Text("driver") is { Length: > 0 } driver && driver != usualDriver)
            {
                yield return $"'{name}' in '{kind}' has the driver '{driver}'; expected '{usualDriver}', or none.";
            }
        }
    }

    private static IEnumerable<string> ProblemsOf(string name, Service service, YamlMappingNode? written, string site)
    {
        var prefix = $"{site}-";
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

        if (written.KeysExcept(ServiceKeys) is { Length: > 0 } others)
        {
            yield return $"The service '{name}' sets {Quoted(others)}, which a site may not.";
        }

        if (written.Map("deploy").KeysExcept(DeployKeys) is { Length: > 0 } deploy)
        {
            yield return $"The service '{name}' sets {Quoted(deploy)} under 'deploy'; expected only {Quoted(DeployKeys)}.";
        }

        if (service.Logging?.Driver is { Length: > 0 } driver && driver != "journald")
        {
            yield return $"The service '{name}' logs with '{driver}'; expected 'journald'. Call WithJournaldLogging on the Compose environment.";
        }

        foreach (var problem in service.Volumes.Select(volume => ProblemOfMount(name, volume.Type, volume.Source, volume.ReadOnly is true, site)).OfType<string>())
        {
            yield return problem;
        }

        if (string.IsNullOrEmpty(service.Deploy?.Resources?.Limits?.Memory))
        {
            yield return $"The service '{name}' has no memory limit. Call WithComposeMemoryLimit on it.";
        }
    }

    private static string? ProblemOfMount(string name, string? type, string? source, bool isReadOnly, string site)
    {
        if (source == ComposeSharedProxyBuilderExtensions.SharedSites)
        {
            return $"The service '{name}' mounts the shared proxy's volume, which controls every site on the server.";
        }

        var folder = $"/srv/{site}/";
        var isOwn = type == "volume" || (type == "bind" && isReadOnly && (IsSetting(source) || IsIn(folder, source)));
        return isOwn ? null : $"The service '{name}' mounts '{source}'; expected a volume, or a file in '{folder}' that it can only read.";
    }

    // The server adds a site to the proxy by looking for the one service on the proxy's network. A site without one may be
    // meant to have no address, which only the server knows.
    private static IEnumerable<string> ProblemsForProxy(ComposeFile file, string site)
    {
        const string Network = ComposeSharedProxyBuilderExtensions.SharedSites;
        var reached = file.Services.Where(service => service.Value.Networks.Contains(Network)).ToArray();
        if (reached.Length > 1)
        {
            yield return $"The proxy sends visitors to one service on the network '{Network}'; {Quoted(reached.Select(service => service.Key))} are on it.";
        }
        else if (reached.Length == 1 && !IsFound(reached[0].Value, site))
        {
            yield return $"The proxy cannot find '{reached[0].Key}': it needs a container name of lowercase letters, digits, and hyphens that starts "
                + $"with '{site}-', and one port in '{PortSetting}'.";
        }
    }

    private static bool IsFound(Service service, string site) =>
        service.ContainerName is { } container
        && container.StartsWith($"{site}-", StringComparison.Ordinal)
        && ContainerName.IsMatch(container)
        && service.Environment.GetValueOrDefault(PortSetting) is { } port
        && (IsSetting(port) || Port.IsMatch(port));

    // The server replaces it with a value that is not known here.
    private static bool IsSetting(string? value) => value?.Contains("${", StringComparison.Ordinal) is true;

    // As an address, because the server's paths have forward slashes, whatever the computer that packs the site uses.
    private static bool IsIn(string folder, string? source) =>
        Uri.TryCreate(new Uri($"file://{folder}"), source, out var path) && path.AbsolutePath.StartsWith(folder, StringComparison.Ordinal);

    private static YamlMappingNode Read(ComposeFile file)
    {
        var yaml = new YamlStream();
        using var text = new StringReader(file.ToYaml());
        yaml.Load(text);
        return (YamlMappingNode)yaml.Documents[0].RootNode;
    }

    private static string Quoted(IEnumerable<string> names) => $"'{string.Join("', '", names)}'";

    [GeneratedRegex(@"^[a-z0-9-]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex ContainerName { get; }

    [GeneratedRegex(@"^[0-9]{1,5}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Port { get; }
}
