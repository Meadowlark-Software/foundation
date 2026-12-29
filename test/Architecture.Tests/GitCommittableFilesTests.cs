using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace Meadowlark.Foundation.Architecture.Tests;

[SuppressMessage("ApiDesign", "RS0030:Do not use banned APIs", Justification = "These tests make a real repository on disk, to ask git about it.")]
public sealed class GitCommittableFilesTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("foundation-tests").FullName;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        // Git makes its objects read-only, which Windows refuses to delete.
        foreach (var file in new DirectoryInfo(_root).EnumerateFiles("*", SearchOption.AllDirectories))
        {
            file.Attributes = FileAttributes.Normal;
        }

        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task TrackedAndNewFilesAreListedAndIgnoredOnesAreNot()
    {
        await GitAsync("init", "--quiet", "--initial-branch=main");
        await WriteAsync(".gitignore", "*.local\n");
        await WriteAsync("tracked.txt", "");
        await GitAsync("add", "tracked.txt");
        await WriteAsync("prix élevé.txt", "");
        await WriteAsync("settings.local", "");

        var files = await new GitCommittableFiles(_root).ListAsync(Token);

        Assert.Equal([".gitignore", "prix élevé.txt", "tracked.txt"], files.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task AFolderInNoRepositoryIsRefusedByName()
    {
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => new GitCommittableFiles(_root).ListAsync(Token));

        Assert.Contains($"'{_root}', which must be in a git repository", refused.Message, StringComparison.Ordinal);
    }

    private Task WriteAsync(string name, string text) => File.WriteAllTextAsync(Path.Combine(_root, name), text, Token);

    private async Task GitAsync(params string[] arguments)
    {
        using var git = Process.Start(new ProcessStartInfo("git", arguments) { WorkingDirectory = _root, RedirectStandardOutput = true })
            ?? throw new InvalidOperationException("git could not be started.");
        await git.StandardOutput.ReadToEndAsync(Token);
        await git.WaitForExitAsync(Token);
        Assert.Equal(0, git.ExitCode);
    }
}
