using System.Xml.Linq;
using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Tests.Shared;

// Static because xUnit reads member data, which lists these files, from static members.
public static class RepositoryFiles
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

    public static async Task<string> ReadSharedVersionAsync() =>
        (await ReadProjectAsync(Path.Combine(RepositoryRoot, "Directory.Build.props"))).Descendants("Version").Single().Value;
}
