namespace Meadowlark.Foundation.Platform.Testing;

// Static because it is found once, from where the test runs, and never changes.

/// <summary>Provides the path of the repository a test runs from, for tests that read files kept in the repository.</summary>
/// <remarks>The root is the nearest directory above the test's binaries that contains <see cref="Marker"/>.</remarks>
public static class RepositoryRoot
{
    /// <summary>The name of the file that marks a repository's root.</summary>
    public const string Marker = "Directory.Packages.props";

    private static readonly Lazy<string> Root = new(() => Containing(Marker));

    /// <summary>Gets the full path of the repository root.</summary>
    /// <exception cref="InvalidOperationException">No directory above the test's binaries contains <see cref="Marker"/>.</exception>
    public static string Path => Root.Value;

    /// <summary>Combines the repository root with a relative path, such as <c>Combine("data", "seed.json")</c>.</summary>
    /// <param name="parts">The parts of the path below the repository root.</param>
    /// <returns>The combined path.</returns>
    /// <exception cref="InvalidOperationException">No directory above the test's binaries contains <see cref="Marker"/>.</exception>
    public static string Combine(params string[] parts) => System.IO.Path.Combine([Path, .. parts]);

    /// <summary>Finds the nearest directory above the test's binaries that contains a file, such as a solution file in a subfolder.</summary>
    /// <param name="fileName">The name of the marker file.</param>
    /// <returns>The full path of the directory.</returns>
    /// <exception cref="InvalidOperationException">No directory above the test's binaries contains <paramref name="fileName"/>.</exception>
    public static string Containing(string fileName) =>
        new PhysicalFileSystem().FindAncestorContaining(AppContext.BaseDirectory, fileName)
        ?? throw new InvalidOperationException($"No directory above '{AppContext.BaseDirectory}' contains '{fileName}'.");
}
