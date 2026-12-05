namespace Meadowlark.Foundation.Platform.Tests;

public sealed class PhysicalSubject : IFileSystemSubject
{
    private readonly PhysicalFileSystem _fileSystem = new();

    public PhysicalSubject()
    {
        Root = Path.Combine(new ProcessEnvironment().TempDirectory, "foundation-tests", Guid.NewGuid().ToString("N"));
        _fileSystem.CreateDirectory(Root);
    }

    public IFileSystem FileSystem => _fileSystem;

    public string Root { get; }

    public TimeProvider Clock => TimeProvider.System;

    public void Dispose() => _fileSystem.DeleteDirectory(Root, recursive: true);
}
