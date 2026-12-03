namespace Meadowlark.Foundation.Platform.Tests;

/// <summary>A file system under test, with an empty directory to work in.</summary>
public interface IFileSystemSubject : IDisposable
{
    IFileSystem FileSystem { get; }

    /// <summary>An existing, empty directory, as a full path.</summary>
    string Root { get; }

    /// <summary>The clock the file system stamps last-write times with.</summary>
    TimeProvider Clock { get; }
}
