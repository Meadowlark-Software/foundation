namespace Meadowlark.Foundation.Platform;

/// <summary>Provides access to files and directories.</summary>
/// <remarks>
/// Implementations throw the same exceptions as <c>System.IO</c> for the same failures, unless a member says otherwise.
/// Relative paths resolve against the current directory.
/// </remarks>
public interface IFileSystem
{
    /// <summary>Gets the file operations.</summary>
    IFileManipulation Files { get; }

    /// <summary>Gets the directory operations.</summary>
    IDirectoryManipulation Directories { get; }
}
