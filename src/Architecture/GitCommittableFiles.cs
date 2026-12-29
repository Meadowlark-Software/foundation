using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Provides the files that git would commit, by asking git.</summary>
[SuppressMessage("ApiDesign", "RS0030:Do not use banned APIs", Justification = "Only git knows what .gitignore and the index leave out, so git is what this wraps.")]
internal sealed class GitCommittableFiles : ICommittableFiles
{
    private readonly string _repositoryRoot;

    public GitCommittableFiles(string repositoryRoot)
    {
        _repositoryRoot = repositoryRoot;
    }

    public async Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken)
    {
        // -z separates paths with a zero byte and leaves them unquoted, so a name in any script reads as it is.
        var start = new ProcessStartInfo("git", ["ls-files", "-z", "--cached", "--others", "--exclude-standard"])
        {
            WorkingDirectory = _repositoryRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        using var git = Process.Start(start) ?? throw new InvalidOperationException("git could not be started.");

        // Read together, since git stops when either pipe is full.
        var output = git.StandardOutput.ReadToEndAsync(cancellationToken);
        var error = git.StandardError.ReadToEndAsync(cancellationToken);
        await Task.WhenAll(output, error).ConfigureAwait(false);
        await git.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

        return git.ExitCode == 0
            ? [.. (await output.ConfigureAwait(false)).Split('\0', StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.Ordinal)]
            : throw new InvalidOperationException(
                $"git could not list the files of '{_repositoryRoot}', which must be in a git repository. git reported '{(await error.ConfigureAwait(false)).Trim()}'.");
    }
}
