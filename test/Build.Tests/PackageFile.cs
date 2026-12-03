using System.Reflection;

namespace MeadowlarkLabs.Foundation.Build.Tests;

/// <summary>Reads a file the build package ships, from the copy embedded in this assembly.</summary>
internal static class PackageFile
{
    public static IReadOnlyList<string> ReadLines(string name)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"No embedded package file named '{name}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
