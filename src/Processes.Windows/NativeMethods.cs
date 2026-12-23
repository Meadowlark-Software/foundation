using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Meadowlark.Foundation.Processes.Windows;

/// <summary>Provides the Windows functions the memory reader calls.</summary>
/// <remarks>
/// <para>
/// None of them changes the target; the privilege functions change only this process's token.
/// </para>
/// <para>
/// A source-generated <c>bool</c> is one byte, so a four-byte <c>BOOL</c> return or <c>out bool</c> needs
/// <c>MarshalAs(UnmanagedType.Bool)</c>, or a failure reads as success.
/// </para>
/// <para>
/// <c>DisableRuntimeMarshalling</c> must stay off, because it disables <c>SetLastError = true</c>, which distinguishes
/// <c>ERROR_ACCESS_DENIED</c> from <c>ERROR_PARTIAL_COPY</c>.
/// </para>
/// </remarks>
internal static partial class NativeMethods
{
    /// <summary><c>PROCESS_VM_READ</c>: reads the process's memory.</summary>
    internal const uint ProcessVmRead = 0x0010;

    /// <summary><c>PROCESS_QUERY_INFORMATION</c>: reads the process's image name, version resource, and bitness.</summary>
    internal const uint ProcessQueryInformation = 0x0400;

    /// <summary><c>ERROR_ACCESS_DENIED</c>: the only error that a privilege can fix.</summary>
    internal const int ErrorAccessDenied = 5;

    /// <summary><c>ERROR_PARTIAL_COPY</c>: a read included an unreadable range.</summary>
    internal const int ErrorPartialCopy = 299;

    /// <summary>Describes a Win32 error code, for an exception message.</summary>
    internal static string DescribeError(int error) =>
        error == ErrorPartialCopy
            ? $"ERROR_PARTIAL_COPY ({error}): part of the range is not readable"
            : error == ErrorAccessDenied
                ? $"ERROR_ACCESS_DENIED ({error}): the handle does not allow this"
                : error == 0
                    ? "no error reported"
                    : $"Win32 error {error}";

    /// <summary><c>ERROR_NOT_ALL_ASSIGNED</c>: the privilege exists but was not granted.</summary>
    internal const int ErrorNotAllAssigned = 1300;

    /// <summary><c>MEM_COMMIT</c>: the state a readable page must be in.</summary>
    internal const uint MemCommit = 0x1000;

    /// <summary><c>MEM_PRIVATE</c>: a heap or other private allocation.</summary>
    internal const uint MemPrivate = 0x20000;

    /// <summary><c>MEM_MAPPED</c>: a file mapping that is not an image.</summary>
    internal const uint MemMapped = 0x40000;

    /// <summary><c>MEM_IMAGE</c>: a module's pages.</summary>
    internal const uint MemImage = 0x1000000;

    /// <summary><c>PAGE_NOACCESS</c>: committed and unreadable.</summary>
    internal const uint PageNoAccess = 0x01;

    /// <summary><c>PAGE_GUARD</c>: committed, but readable only once.</summary>
    internal const uint PageGuard = 0x100;

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial nint OpenProcess(
        uint desiredAccess,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandle,
        uint processId);

    /// <remarks>
    /// Windows checks the whole range before copying anything and fails if any part is inaccessible, so a read never
    /// returns part of a range.
    /// </remarks>
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static unsafe partial bool ReadProcessMemory(
        SafeProcessHandle process,
        nint address,
        void* buffer,
        nuint size,
        out nuint read);

    /// <remarks>
    /// The return value is the number of bytes written, which is smaller but nonzero for a partial fill, so the caller
    /// compares it with <c>Unsafe.SizeOf&lt;MemoryBasicInformation&gt;()</c>.
    /// </remarks>
    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial nuint VirtualQueryEx(
        SafeProcessHandle process,
        nint address,
        out MemoryBasicInformation information,
        nuint length);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool IsWow64Process(
        SafeProcessHandle process,
        [MarshalAs(UnmanagedType.Bool)] out bool isWow64);

    [LibraryImport("kernel32.dll")]
    internal static partial nint GetCurrentProcess();

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool CloseHandle(nint handle);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool OpenProcessToken(
        nint process,
        uint desiredAccess,
        out nint token);

    [LibraryImport("advapi32.dll", EntryPoint = "LookupPrivilegeValueW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool LookupPrivilegeValue(string? system, string name, out Luid luid);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool AdjustTokenPrivileges(
        nint token,
        [MarshalAs(UnmanagedType.Bool)] bool disableAllPrivileges,
        ref TokenPrivileges newState,
        uint bufferLength,
        nint previousState,
        nint returnLength);

    /// <summary>Represents a locally unique identifier, as the privilege functions use it.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct Luid
    {
        public uint LowPart;
        public int HighPart;
    }

    /// <summary>Represents one privilege's new state: a variable-length array declared with a single entry.</summary>
    /// <remarks><see cref="Attributes"/> is <see cref="PrivilegeEnabled"/> to enable the privilege, or 0 to disable it.</remarks>
    [StructLayout(LayoutKind.Sequential)]
    internal struct TokenPrivileges
    {
        public uint PrivilegeCount;
        public Luid Privilege;
        public uint Attributes;
    }

    /// <summary><c>SE_PRIVILEGE_ENABLED</c>.</summary>
    internal const uint PrivilegeEnabled = 0x00000002;

    /// <summary>Represents what Windows reports about one region of the target's address space.</summary>
    /// <remarks>
    /// This is the x64 layout; without <see cref="PartitionId"/>, <see cref="RegionSize"/> would be four bytes off.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    internal struct MemoryBasicInformation
    {
        public nint BaseAddress;
        public nint AllocationBase;
        public uint AllocationProtect;
        public ushort PartitionId;
        public nuint RegionSize;
        public uint State;
        public uint Protect;
        public uint Type;
    }
}
