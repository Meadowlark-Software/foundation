namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>
/// The repository a test runs from, for a test that reads files kept in it, such as a fixture, a project file or the
/// API's document: the nearest folder above the test's own binaries that holds <c>Directory.Packages.props</c>, which
/// only a repository's root does.
/// </summary>
/// <remarks>Static because it is found once, from where the test runs, and never changes.</remarks>
public static class RepositoryRoot
{
    /// <summary>The file that marks a repository's root.</summary>
    public const string Marker = "Directory.Packages.props";

    private static readonly Lazy<string> Root = new(() => Containing(Marker));

    /// <summary>The repository root's full path.</summary>
    /// <exception cref="InvalidOperationException">No folder above the test's binaries holds <see cref="Marker"/>.</exception>
    public static string Path => Root.Value;

    /// <summary>A path below the repository root, such as <c>Combine("data", "seed.json")</c>.</summary>
    public static string Combine(params string[] parts) => System.IO.Path.Combine([Path, .. parts]);

    /// <summary>
    /// The nearest folder above the test's binaries that holds <paramref name="fileName"/>, for a repository whose tests
    /// look for another marker, such as a solution file in a subfolder.
    /// </summary>
    /// <exception cref="InvalidOperationException">No folder above the test's binaries holds <paramref name="fileName"/>.</exception>
    public static string Containing(string fileName) =>
        new PhysicalFileSystem().FindAncestorContaining(AppContext.BaseDirectory, fileName)
        ?? throw new InvalidOperationException($"No folder above {AppContext.BaseDirectory} holds {fileName}.");
}
