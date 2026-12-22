using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Opens a target through the process manager, and for writing, through a handle of its own.</summary>
internal sealed class RemoteProcessOpener : IRemoteProcessOpener
{
    private readonly CreateRemoteProcess _create;

    public RemoteProcessOpener(CreateRemoteProcess create)
    {
        _create = create;
    }

    /// <inheritdoc />
    public RemoteProcess Open(int processId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(processId);

        var process = _create(processId, writeHandle: 0);

        try
        {
            // Reading `Target` opens the process, so its checks fail here rather than at the first read. `OpenForWrite` does
            // not do this, because its callers may write without reading.
            _ = process.Target;
        }
        catch
        {
            process.Dispose();
            throw;
        }

        return process;
    }

    /// <inheritdoc />
    public RemoteProcess OpenForWrite(int processId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(processId);

        // Only this handle may be passed to `WriteProcessMemory`; reads use a separate handle from the process manager.
        var handle = PatchNativeApi.OpenProcess(PatchNativeApi.WriteAccess, false, (uint)processId);

        if (handle == 0)
        {
            throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                $"OpenProcess could not open process {processId} for writing. The process may have exited, or may be " +
                "running at a higher integrity level than this one.");
        }

        return _create(processId, handle);
    }
}
