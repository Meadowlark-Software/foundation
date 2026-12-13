using System.Xml.Linq;
using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Tests.Shared;

// Static because xUnit reads member data, which lists these files, from static members.
public static class RepositoryFiles
{
    public const string SolutionFile = "Foundation.slnx";

    public static readonly PhysicalFileSystem FileSystem = new();

    public static string RepositoryRoot => Platform.Testing.RepositoryRoot.Path;

    public static CancellationToken Token => TestContext.Current.CancellationToken;

    public static async Task<XDocument> ReadProjectAsync(string project) =>
        XDocument.Parse(await FileSystem.Files.ReadTextAsync(project, Token));

    public static async Task<string> ReadSharedVersionAsync() =>
        (await ReadProjectAsync(Path.Combine(RepositoryRoot, "Directory.Build.props"))).Descendants("Version").Single().Value;
}
