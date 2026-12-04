using System.Xml.Linq;
using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Reads every <c>*.csproj</c> file of a repository outside <c>bin</c> and <c>obj</c>.</summary>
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
            if (relative.Split('/').Any(part => part is "bin" or "obj"))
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
}
