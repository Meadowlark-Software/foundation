namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>How an <see cref="InMemoryFileSystem"/> resolves and compares paths.</summary>
public sealed record InMemoryFileSystemOptions
{
    /// <summary>The directory relative paths resolve against; by default the root of the operating system's paths.</summary>
    public string CurrentDirectory { get; init; } = OperatingSystem.IsWindows() ? @"C:\" : "/";

    /// <summary>Whether paths that differ only in case name the same entry; false by default, the strictest choice.</summary>
    public bool IgnoreCase { get; init; }
}
