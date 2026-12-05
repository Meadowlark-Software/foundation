namespace Meadowlark.Foundation.Platform.Tests;

public interface IFileSystemSubject : IDisposable
{
    IFileSystem FileSystem { get; }

    string Root { get; }

    TimeProvider Clock { get; }
}
