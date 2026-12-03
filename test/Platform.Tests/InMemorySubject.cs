using Meadowlark.Foundation.Platform.Testing;

namespace Meadowlark.Foundation.Platform.Tests;

/// <summary>An in-memory file system with a fixed clock, working in a directory under its root.</summary>
public sealed class InMemorySubject : IFileSystemSubject
{
    private static readonly DateTimeOffset StartOfTest = new(2026, 12, 3, 9, 30, 0, TimeSpan.Zero);

    private readonly FixedTimeProvider _clock = new(StartOfTest);

    public InMemorySubject()
    {
        var fileSystem = new InMemoryFileSystem(_clock);
        Root = Path.Combine(new InMemoryFileSystemOptions().CurrentDirectory, "work");
        fileSystem.CreateDirectory(Root);
        FileSystem = fileSystem;
    }

    public IFileSystem FileSystem { get; }

    public string Root { get; }

    public TimeProvider Clock => _clock;

    public void Dispose()
    {
    }
}
