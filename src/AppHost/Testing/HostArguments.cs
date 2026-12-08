namespace Meadowlark.Foundation.AppHost.Testing;

/// <summary>
/// Writes an environment as the command-line arguments that give a host the same configuration, so the host reads them
/// from its first line, as it reads its environment, without the variables of this process changing for every other test.
/// </summary>
/// <remarks>Static because it holds only pure functions.</remarks>
internal static class HostArguments
{
    /// <summary>The prefix whose variables every host also reads without it, into its host configuration.</summary>
    private static readonly string[] HostPrefixes = ["DOTNET_"];

    /// <summary>The prefixes whose variables a web host also reads without them: the generic host's, and ASP.NET's.</summary>
    private static readonly string[] WebHostPrefixes = ["DOTNET_", "ASPNETCORE_"];

    /// <summary>
    /// Each variable as <c>--key=value</c>, its <c>__</c> written as <c>:</c>, as the environment's configuration does; a
    /// variable with a prefix the host reads, <c>DOTNET_</c>, and <c>ASPNETCORE_</c> when <paramref name="webHost"/>, a
    /// second time without it; the host's environment as <c>Production</c>, as deployed, unless a variable names one; and
    /// the content root when <paramref name="contentRoot"/> is given.
    /// </summary>
    public static string[] From(IReadOnlyDictionary<string, string> environment, string? contentRoot, bool webHost)
    {
        var prefixes = webHost ? WebHostPrefixes : HostPrefixes;
        var arguments = new List<string>();
        var namesEnvironment = false;
        foreach (var (name, value) in environment.OrderBy(variable => variable.Key, StringComparer.Ordinal))
        {
            var key = name.Replace("__", ":", StringComparison.Ordinal);
            arguments.Add($"--{key}={value}");
            foreach (var prefix in prefixes.Where(prefix => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            {
                var unprefixed = key[prefix.Length..];
                arguments.Add($"--{unprefixed}={value}");
                namesEnvironment |= string.Equals(unprefixed, "ENVIRONMENT", StringComparison.OrdinalIgnoreCase);
            }
        }

        if (!namesEnvironment)
        {
            arguments.Add("--environment=Production");
        }

        if (contentRoot is not null)
        {
            arguments.Add($"--contentRoot={contentRoot}");
        }

        return [.. arguments];
    }
}
