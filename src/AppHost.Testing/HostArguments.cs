namespace Meadowlark.Foundation.AppHost.Testing;

// Static because it holds only pure functions.

/// <summary>
/// Provides a method that writes an environment as the command-line arguments that give a host the same configuration,
/// without changing this process's environment variables for other tests.
/// </summary>
internal static class HostArguments
{
    /// <summary>The prefixes that every host also reads its host configuration without.</summary>
    private static readonly string[] HostPrefixes = ["DOTNET_"];

    /// <summary>The prefixes that a web host also reads without: the generic host's and ASP.NET Core's.</summary>
    private static readonly string[] WebHostPrefixes = ["DOTNET_", "ASPNETCORE_"];

    /// <summary>
    /// Gets each variable as <c>--key=value</c>, with <c>__</c> written as <c>:</c>; again without its prefix when the host
    /// reads that prefix; <c>--environment=Production</c> unless a variable names an environment; and the content root when
    /// <paramref name="contentRoot"/> is given.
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
