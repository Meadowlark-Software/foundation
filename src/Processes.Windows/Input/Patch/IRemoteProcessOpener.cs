using System.ComponentModel;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Defines methods that open a <see cref="RemoteProcess"/> for reading or for writing.</summary>
public interface IRemoteProcessOpener
{
    /// <summary>Opens a process for reading.</summary>
    /// <param name="processId">The process ID.</param>
    /// <returns>The opened process, which the caller must dispose.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="processId"/> is zero or negative.</exception>
    /// <exception cref="InvalidOperationException">
    /// No process has the ID <paramref name="processId"/>, or it or this process is not 64-bit.
    /// </exception>
    /// <exception cref="Win32Exception">The process exists but cannot be opened.</exception>
    /// <remarks>The process is opened with <see cref="PatchNativeApi.ReadOnlyAccess"/> only.</remarks>
    RemoteProcess Open(int processId);

    /// <summary>Opens a process for reading and writing.</summary>
    /// <param name="processId">The process ID.</param>
    /// <returns>The opened process, which the caller must dispose.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="processId"/> is zero or negative.</exception>
    /// <exception cref="Win32Exception">The process does not exist or cannot be opened for writing.</exception>
    /// <remarks>This method is separate from <see cref="Open"/> so that a write is visible at the call site.</remarks>
    RemoteProcess OpenForWrite(int processId);
}
