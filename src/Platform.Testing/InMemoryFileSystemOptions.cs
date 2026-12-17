namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>Represents options that control how an <see cref="InMemoryFileSystem"/> resolves and compares paths.</summary>
public sealed record InMemoryFileSystemOptions
{
    /// <summary>Gets the directory that relative paths are resolved against. The default is the file system root.</summary>
    public string CurrentDirectory { get; init; } = OperatingSystem.IsWindows() ? @"C:\" : "/";

    /// <summary>
    /// Gets a value indicating whether paths that differ only in case refer to the same entry. The default is
    /// <see langword="false"/>.
    /// </summary>
    public bool IgnoreCase { get; init; }
}
