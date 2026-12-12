using System.ComponentModel;
using System.Runtime.InteropServices;
using Meadowlark.Foundation.Processes;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Opens a target through the process manager, and for writing through its own handle.</summary>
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
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(processId, nameof(processId));

        // `WindowsProcessManager.OpenById` is the one answer to what "the target" is; this type reaches
        // it through `Target`.
        var process = _create(processId, writeHandle: 0);

        try
        {
            // Its checks (64-bit host, existence, bitness, modules, access) all run inside this access, and
            // `Target` caches what it returns. `OpenForWrite` deliberately does not do this: its callers may write
            // without reading, and the read handle stays unopened for them.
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
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(processId, nameof(processId));

        // Two handles on one process: the read handle, opened by `WindowsProcessManager`, and this one,
        // which is the only handle that may pass to `WriteProcessMemory`. A refused open is the
        // write path's own condition — it is the same refusal that would silently drop a posted message.
        var handle = PatchNativeApi.OpenProcess(PatchNativeApi.WriteAccess, false, (uint)processId);

        if (handle == 0)
        {
            throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                $"OpenProcess could not open process {processId} for writing. A refused open is usually a " +
                "process that has exited, or one running at a higher integrity level than this tool — which is " +
                "the same refusal that would silently drop a posted message, so it is worth reading as a " +
                "condition of the whole session rather than of one call.");
        }

        return _create(processId, handle);
    }
}
