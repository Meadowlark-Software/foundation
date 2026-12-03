using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Finds and parses the files of a <see cref="SourceSet"/>.</summary>
internal sealed class SourceReader
{
    private static readonly string[] BuildOutput = ["bin", "obj"];

    private readonly SourceSet _sources;

    public SourceReader(SourceSet sources)
    {
        _sources = sources;
    }

    public async Task<IReadOnlyList<SourceFile>> ReadAsync(CancellationToken cancellationToken)
    {
        var files = new List<SourceFile>();
        foreach (var directory in _sources.Directories)
        {
            var full = Path.GetFullPath(directory, _sources.RepositoryRoot);
            foreach (var path in _sources.FileSystem.GetFiles(full, "*.cs", recursive: true))
            {
                var relative = Path.GetRelativePath(_sources.RepositoryRoot, path).Replace('\\', '/');
                if (relative.Split('/').Any(part => BuildOutput.Contains(part, StringComparer.Ordinal)))
                {
                    continue;
                }

                var text = await _sources.FileSystem.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
                files.Add(new SourceFile(relative, CSharpSyntaxTree.ParseText(text, path: relative, cancellationToken: cancellationToken)));
            }
        }

        return files;
    }
}
