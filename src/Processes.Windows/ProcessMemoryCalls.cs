using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Meadowlark.Foundation.Processes.Windows;

/// <summary>The two kernel calls a reader makes on a process, counted.</summary>
/// <remarks>Does not own the handle; the reader that made it disposes it.</remarks>
internal sealed class ProcessMemoryCalls
{
    private long _reads;
    private long _queries;
    private long _bytes;

    private readonly SafeProcessHandle _process;

    public ProcessMemoryCalls(SafeProcessHandle process)
    {
        _process = process;
    }

    /// <summary>The totals so far; searches read from several workers, so the three need not agree.</summary>
    public MemoryReadCounts Counts =>
        new(Interlocked.Read(ref _reads), Interlocked.Read(ref _queries), Interlocked.Read(ref _bytes));

    /// <summary>One <c>ReadProcessMemory</c> of the whole of <paramref name="destination"/>.</summary>
    /// <returns>Whether the kernel reported success; <paramref name="read"/> still has to be compared with the length.</returns>
    public bool TryRead(nint address, Span<byte> destination, out nuint read, out int error)
    {
        Interlocked.Increment(ref _reads);

        bool succeeded;

        unsafe
        {
            fixed (byte* buffer = &MemoryMarshal.GetReference(destination))
            {
                succeeded = NativeMethods.ReadProcessMemory(_process, address, buffer, (nuint)destination.Length, out read);
            }
        }

        error = succeeded ? 0 : Marshal.GetLastPInvokeError();

        if (succeeded)
        {
            Interlocked.Add(ref _bytes, (long)read);
        }

        return succeeded;
    }

    /// <summary>One <c>VirtualQueryEx</c> at <paramref name="address"/>.</summary>
    /// <returns>How many bytes of <paramref name="information"/> the kernel wrote.</returns>
    public nuint Query(nint address, out NativeMethods.MemoryBasicInformation information, out int error)
    {
        Interlocked.Increment(ref _queries);

        var size = (nuint)System.Runtime.CompilerServices.Unsafe.SizeOf<NativeMethods.MemoryBasicInformation>();
        var written = NativeMethods.VirtualQueryEx(_process, address, out information, size);

        error = written == size ? 0 : Marshal.GetLastPInvokeError();

        return written;
    }
}
