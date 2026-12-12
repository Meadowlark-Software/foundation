using System.ComponentModel;
using System.Runtime.InteropServices;
using Meadowlark.Foundation.Processes;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Opens a <see cref="RemoteProcess"/>, for reading or for patching.</summary>
public interface IRemoteProcessOpener
{
    /// <summary>Opens a process for reading.</summary>
    /// <param name="processId">The target's process id.</param>
    /// <returns>A handle that must be disposed.</returns>
    /// <remarks>
    /// Resolved now, not lazily, so a bad id is "no such process" rather than a later read refusal. Access is
    /// <see cref="PatchNativeApi.ReadOnlyAccess"/> only. A missing process throws <see cref="InvalidOperationException"/>; a
    /// <see cref="Win32Exception"/> means the process exists but may not be opened.
    /// </remarks>
    RemoteProcess Open(int processId);

    /// <summary>Opens a process for patching, which is wider than <see cref="Open"/> and separate from it.</summary>
    /// <param name="processId">The target's process id.</param>
    /// <returns>A handle that must be disposed.</returns>
    /// <remarks>
    /// Separate from <see cref="Open"/> so a read-only open cannot become writable by a changed default, and the write is
    /// visible at the call site.
    /// </remarks>
    RemoteProcess OpenForWrite(int processId);
}
