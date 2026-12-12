using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Meadowlark.Foundation.Processes.Windows;

/// <summary>
/// The reader's entire interop surface.
/// </summary>
/// <remarks>
/// <para>
/// None of these mutates the target; the privilege calls adjust only this process's own token.
/// </para>
/// <para>
/// A source-generated <c>bool</c> is one byte: a four-byte <c>BOOL</c> return or <c>out bool</c> needs
/// <c>MarshalAs(UnmanagedType.Bool)</c>, or a failed read reads as success.
/// </para>
/// <para>
/// <c>DisableRuntimeMarshalling</c> must stay off: it disables <c>SetLastError = true</c>, which tells
/// <c>ERROR_ACCESS_DENIED</c> from <c>ERROR_PARTIAL_COPY</c>.
/// </para>
/// </remarks>
internal static partial class NativeMethods
{
    /// <summary>Read the target's memory.</summary>
    internal const uint ProcessVmRead = 0x0010;

    /// <summary>Read the target's image name and version resource, and ask about its bitness.</summary>
    internal const uint ProcessQueryInformation = 0x0400;

    /// <summary>ERROR_ACCESS_DENIED — the one error that a privilege can fix.</summary>
    internal const int ErrorAccessDenied = 5;

    /// <summary>ERROR_PARTIAL_COPY — what a read of an unreadable range reports.</summary>
    internal const int ErrorPartialCopy = 299;

    /// <summary>A Win32 error code in words, for a refusal's message.</summary>
    internal static string DescribeError(int error) =>
        error == ErrorPartialCopy
            ? $"ERROR_PARTIAL_COPY ({error}): part of the range is not readable"
            : error == ErrorAccessDenied
                ? $"ERROR_ACCESS_DENIED ({error}): the handle does not allow this"
                : error == 0
                    ? "no error reported"
                    : $"Win32 error {error}";

    /// <summary>ERROR_NOT_ALL_ASSIGNED — the privilege exists but was not granted.</summary>
    internal const int ErrorNotAllAssigned = 1300;

    /// <summary>MEM_COMMIT, the state a readable page must be in.</summary>
    internal const uint MemCommit = 0x1000;

    /// <summary>MEM_PRIVATE — a heap or other private allocation, which is where runtime state lives.</summary>
    internal const uint MemPrivate = 0x20000;

    /// <summary>MEM_MAPPED — a file mapping that is not an image.</summary>
    internal const uint MemMapped = 0x40000;

    /// <summary>MEM_IMAGE — a module's own pages.</summary>
    internal const uint MemImage = 0x1000000;

    /// <summary>PAGE_NOACCESS — committed and deliberately unreadable.</summary>
    internal const uint PageNoAccess = 0x01;

    /// <summary>PAGE_GUARD — committed, readable once, and not a place to read target state from.</summary>
    internal const uint PageGuard = 0x100;

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial nint OpenProcess(
        uint desiredAccess,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandle,
        uint processId);

    /// <remarks>
    /// The system verifies the whole range before transferring anything and fails if any part is
    /// inaccessible, so a struct being rewritten while it is read is a clean failure rather than a
    /// half-old result.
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
    /// The return value is the number of bytes written to the buffer, and a partial fill returns a
    /// smaller non-zero value that looks like success — so the caller compares it against
    /// <c>Unsafe.SizeOf&lt;MemoryBasicInformation&gt;()</c> rather than trusting non-zero.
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

    /// <summary>A locally unique identifier, as the privilege APIs use them.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct Luid
    {
        public uint LowPart;
        public int HighPart;
    }

    /// <summary>
    /// One privilege's new state; the API takes a variable-length array and this declares the single
    /// entry that layout describes.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct TokenPrivileges
    {
        public uint PrivilegeCount;
        public Luid Privileges;
    }

    /// <summary>
    /// What Windows reports about one region of the target's address space.
    /// </summary>
    /// <remarks>
    /// The x64 layout; omitting <see cref="PartitionId"/> would shift <see cref="RegionSize"/> four bytes. The reader asserts
    /// the returned size against <c>Unsafe.SizeOf&lt;MemoryBasicInformation&gt;()</c>.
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
