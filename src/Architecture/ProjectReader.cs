using System.Xml.Linq;
using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Architecture;

/// <summary>
/// Reads every <c>*.csproj</c> file of a repository outside <c>bin</c> and <c>obj</c>, and outside the content of a
/// <c>dotnet new</c> template, a folder holding <c>.template.config/template.json</c>, whose projects belong to the
/// repositories it creates.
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
        foreach (var path in _fileSystem.GetFiles(_repositoryRoot, "*.csproj", recursive: true))
        {
            var relative = Path.GetRelativePath(_repositoryRoot, path).Replace('\\', '/');
            var folders = relative.Split('/')[..^1];
            // A folder whose name starts with a dot, such as .claude/worktrees or .git, holds copies or tools, not projects.
            if (folders.Any(folder => folder is "bin" or "obj" || folder.StartsWith('.', StringComparison.Ordinal)) || IsTemplateContent(folders))
            {
                continue;
            }

            projects.Add(new ProjectFile
            {
                Name = Path.GetFileNameWithoutExtension(path),
                RelativePath = relative,
                Xml = XDocument.Parse(await _fileSystem.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false)),
            });
        }

        return projects;
    }

    // Asked of each folder rather than found by listing, since a listing skips hidden folders such as .template.config.
    private bool IsTemplateContent(string[] folders)
    {
        for (var depth = folders.Length; depth > 0; depth--)
        {
            var folder = Path.Combine([_repositoryRoot, .. folders[..depth]]);
            if (_fileSystem.FileExists(Path.Combine(folder, ".template.config", "template.json")))
            {
                return true;
            }
        }

        return false;
    }
}
