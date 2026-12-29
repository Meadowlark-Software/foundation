using System.Text;
using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Represents a check that no file git would commit holds what looks like a secret.</summary>
/// <remarks>
/// <para>
/// Each tracked file, and each new file git does not ignore, is searched for secrets whose shape is unmistakable, such as a
/// private key, a GitHub token, or a database password for another host. A secret of any other shape is not found, and
/// neither is one in the history. A violation names the file, the line, and the kind of secret, never its text.
/// </para>
/// <para>
/// Git is started to list the files, so it must be installed and the root must be in a repository. A binary file, which
/// is one that contains a zero byte, is skipped.
/// </para>
/// </remarks>
public sealed class CommittedSecretsCheck : IArchitectureCheck
{
    private readonly IFileSystem _fileSystem;
    private readonly string _repositoryRoot;
    private readonly IReadOnlyCollection<string> _exceptions;
    private readonly ICommittableFiles _files;

    /// <summary>Initializes a new instance of the <see cref="CommittedSecretsCheck"/> class.</summary>
    /// <param name="repositoryRoot">The path of the repository root.</param>
    /// <param name="exceptions">
    /// The paths, relative to the root, of files that may hold what looks like a secret, such as a key that only a test
    /// uses, or <see langword="null"/> for none. An exception that no longer applies is reported.
    /// </param>
    /// <param name="fileSystem">The file system to read from, or <see langword="null"/> to read the disk.</param>
    public CommittedSecretsCheck(string repositoryRoot, IReadOnlyCollection<string>? exceptions = null, IFileSystem? fileSystem = null)
        : this(repositoryRoot, exceptions, fileSystem, new GitCommittableFiles(repositoryRoot))
    {
    }

    internal CommittedSecretsCheck(
        string repositoryRoot, IReadOnlyCollection<string>? exceptions, IFileSystem? fileSystem, ICommittableFiles files)
    {
        _fileSystem = fileSystem ?? new PhysicalFileSystem();
        _repositoryRoot = repositoryRoot;
        _exceptions = exceptions ?? [];
        _files = files;
    }

    /// <inheritdoc/>
    public string Name => "No file git would commit holds a secret";

    /// <inheritdoc/>
    public async Task<CheckResult> RunAsync(CancellationToken cancellationToken)
    {
        var inspected = new List<string>();
        var violations = new List<Violation>();
        foreach (var file in await _files.ListAsync(cancellationToken).ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = Path.Combine(_repositoryRoot, file);

            // Git still lists a file deleted but not yet committed, and lists a submodule as its folder.
            if (!_fileSystem.Files.Exists(path))
            {
                continue;
            }

            var content = _fileSystem.Files.ReadBytes(path);
            if (content.AsSpan().Contains((byte)0))
            {
                continue;
            }

            inspected.Add(file);
            violations.AddRange(SecretsIn(file, Encoding.UTF8.GetString(content)));
        }

        return new CheckResult { Check = Name, Inspected = inspected, Violations = KnownExceptions.Apply(violations, _exceptions) };
    }

    private static IEnumerable<Violation> SecretsIn(string file, string text) =>
        SecretPatterns.All
            .SelectMany(secret => secret.Pattern.Matches(text).Select(match => (Line: LineAt(text, match.Index), secret.Kind)))
            .Distinct()
            .OrderBy(found => found.Line)
            .Select(found => Violation.Of(
                file,
                $"looks like it holds {found.Kind}; revoke it if it was ever pushed, and keep it in user secrets or a secret store",
                $"{file}:{found.Line}"));

    private static int LineAt(string text, int index) => text.AsSpan(0, index).Count('\n') + 1;
}
