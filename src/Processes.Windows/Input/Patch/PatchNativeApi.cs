using System.Runtime.InteropServices;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Provides the <c>kernel32</c> and <c>user32</c> functions that patched input calls.</summary>
/// <remarks>
/// This is the package's only write path; <c>WritePathTests</c> fails if anything outside this folder declares a writer.
/// </remarks>
internal static partial class PatchNativeApi
{
    /// <summary><c>PROCESS_QUERY_INFORMATION</c>: reads the process's module list and basic information.</summary>
    public const uint ProcessQueryInformation = 0x0400;

    /// <summary><c>PROCESS_VM_READ</c>: reads the process's memory.</summary>
    public const uint ProcessVmRead = 0x0010;

    /// <summary><c>PROCESS_VM_OPERATION</c>: changes the process's memory protection, which a write needs.</summary>
    public const uint ProcessVmOperation = 0x0008;

    /// <summary><c>PROCESS_VM_WRITE</c>: writes the process's memory.</summary>
    public const uint ProcessVmWrite = 0x0020;

    /// <summary>The access a process is opened with for reading.</summary>
    public const uint ReadOnlyAccess = ProcessQueryInformation | ProcessVmRead;

    /// <summary>The access a process is opened with for patching.</summary>
    /// <remarks>A write into a code page needs <see cref="ProcessVmOperation"/> to change the page's protection.</remarks>
    public const uint WriteAccess = ReadOnlyAccess | ProcessVmOperation | ProcessVmWrite;

    [LibraryImport("kernel32.dll", SetLastError = true)]
    public static partial nint OpenProcess(
        uint desiredAccess,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandle,
        uint processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool CloseHandle(nint handle);

    /// <summary>Writes bytes into another process; the package's only write function.</summary>
    /// <remarks>
    /// It changes page protection itself, so <c>VirtualProtectEx</c> is not declared, and an image page it writes becomes a
    /// copy private to the target.
    /// </remarks>
    [LibraryImport("kernel32.dll", EntryPoint = "WriteProcessMemory", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool WriteProcessMemory(
        nint process,
        nint address,
        ReadOnlySpan<byte> buffer,
        nuint size,
        out nuint written);

    /// <summary>Flushes the processor's instruction cache for a range, so newly written code is executed.</summary>
    /// <remarks>Windows requires this after modifying code, although x86-64 usually does not need it.</remarks>
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool FlushInstructionCache(nint process, nint address, nuint size);

    /// <summary>Gets the thread and process that own a window.</summary>
    [LibraryImport("user32.dll", SetLastError = true)]
    public static partial uint GetWindowThreadProcessId(nint window, out uint processId);

    /// <summary>Gets whether a key or button is physically down on this machine, in the result's high bit.</summary>
    [LibraryImport("user32.dll")]
    internal static partial short GetAsyncKeyState(int virtualKey);

}
