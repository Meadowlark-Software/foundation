using System.Xml.Linq;
using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Architecture;

/// <summary>
/// Provides a reader for a repository's <c>*.csproj</c> files, excluding those in <c>bin</c>, <c>obj</c>, a folder
/// whose name starts with a dot, or <c>dotnet new</c> template content (a folder that contains
/// <c>.template.config/template.json</c>).
/// </summary>
internal sealed class ProjectReader
{
    private readonly IFileSystem _fileSystem;
    private readonly string _repositoryRoot;

    public ProjectReader(IFileSystem fileSystem, string repositoryRoot)
    {
        _fileSystem = fileSystem;
        _repositoryRoot = repositoryRoot;
    }

    public async Task<IReadOnlyList<ProjectFile>> ReadAsync(CancellationToken cancellationToken)
    {
        var projects = new List<ProjectFile>();
        foreach (var path in _fileSystem.Directories.EnumerateFilesRecursively(_repositoryRoot, "*.csproj"))
        {
            var relative = Path.GetRelativePath(_repositoryRoot, path).Replace('\\', '/');
            var folders = relative.Split('/')[..^1];
            // A folder whose name starts with a dot, such as .claude or .git, contains copies or tools, not projects.
            if (folders.Any(folder => folder is "bin" or "obj" || folder.StartsWith('.', StringComparison.Ordinal)) || IsTemplateContent(folders))
            {
                continue;
            }

            projects.Add(new ProjectFile
            {
                Name = Path.GetFileNameWithoutExtension(path),
                RelativePath = relative,
                Xml = XDocument.Parse(await _fileSystem.Files.ReadTextAsync(path, cancellationToken).ConfigureAwait(false)),
            });
        }

        return projects;
    }

    private bool IsTemplateContent(string[] folders)
    {
        for (var depth = folders.Length; depth > 0; depth--)
        {
            var folder = Path.Combine([_repositoryRoot, .. folders[..depth]]);
            if (_fileSystem.Files.Exists(Path.Combine(folder, ".template.config", "template.json")))
            {
                return true;
            }
        }

        return false;
    }
}
