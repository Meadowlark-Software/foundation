namespace Meadowlark.Foundation.Platform;

/// <summary>Reads and writes files and directories.</summary>
/// <remarks>
/// Every implementation throws the exception types <c>System.IO</c> throws for the same failures, except where a member
/// says otherwise. Relative paths resolve against the implementation's current directory. <see cref="Path"/> arithmetic
/// is not part of it, and the directory for temporary files is <see cref="IEnvironment.TempDirectory"/>.
/// </remarks>
public interface IFileSystem
{
    /// <summary>What reads, writes, moves or deletes one file.</summary>
    IFileManipulation Files { get; }

    /// <summary>What creates, deletes, lists or ascends a directory.</summary>
    IDirectoryManipulation Directories { get; }
}
