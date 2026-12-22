using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Meadowlark.Foundation.Processes.Windows;

/// <summary>Makes and counts the two kernel calls a reader makes on a process.</summary>
/// <remarks>It does not own the handle; the reader that created it disposes it.</remarks>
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

    /// <summary>Gets the totals so far; searches read from several threads, so the three may not agree.</summary>
    public MemoryReadCounts Counts =>
        new(Interlocked.Read(ref _reads), Interlocked.Read(ref _queries), Interlocked.Read(ref _bytes));

    /// <summary>Calls <c>ReadProcessMemory</c> to fill <paramref name="destination"/>.</summary>
    /// <returns><see langword="true"/> if the kernel reported success; otherwise, <see langword="false"/>.</returns>
    /// <remarks>Also compare <paramref name="read"/> with the length of <paramref name="destination"/>.</remarks>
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

    /// <summary>Calls <c>VirtualQueryEx</c> at <paramref name="address"/>.</summary>
    /// <returns>The number of bytes of <paramref name="information"/> the kernel wrote.</returns>
    public nuint Query(nint address, out NativeMethods.MemoryBasicInformation information, out int error)
    {
        Interlocked.Increment(ref _queries);

        var size = (nuint)System.Runtime.CompilerServices.Unsafe.SizeOf<NativeMethods.MemoryBasicInformation>();
        var written = NativeMethods.VirtualQueryEx(_process, address, out information, size);

        error = written == size ? 0 : Marshal.GetLastPInvokeError();

        return written;
    }
}
