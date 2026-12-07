using System.Xml.Linq;
using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Tests;

/// <summary>This repository's own files, read by the tests that check them; each test project that does links this file.</summary>
/// <remarks>Static, because xUnit reads member data, which lists these files, from static members.</remarks>
internal static class RepositoryFiles
{
    public const string SolutionFile = "Foundation.slnx";

    public static readonly PhysicalFileSystem FileSystem = new();

    private static readonly Lazy<string> Root = new(() =>
        FileSystem.FindAncestorContaining(AppContext.BaseDirectory, SolutionFile)
        ?? throw new InvalidOperationException($"No directory above '{AppContext.BaseDirectory}' contains {SolutionFile}."));

    public static string RepositoryRoot => Root.Value;

    public static CancellationToken Token => TestContext.Current.CancellationToken;

    public static async Task<XDocument> ReadProjectAsync(string project) =>
        XDocument.Parse(await FileSystem.ReadAllTextAsync(project, Token));

    public static async Task<string> ReadVersionAsync(string project) =>
        (await ReadProjectAsync(project)).Descendants("Version").Single().Value;
}
