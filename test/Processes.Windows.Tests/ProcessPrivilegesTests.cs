using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Meadowlark.Foundation.Processes.Windows.Tests;

/// <summary>Tests that the debug privilege is enabled when this process says it is.</summary>
public sealed partial class ProcessPrivilegesTests
{
    private const uint TokenAdjustPrivileges = 0x0020;
    private const uint TokenQuery = 0x0008;

    /// <remarks>Windows reads 16 bytes, so a shorter structure would leave the attributes to whatever follows it.</remarks>
    [Fact]
    public void TheNewStateHasTheLayoutWindowsReads()
    {
        Assert.Equal(16, Marshal.SizeOf<NativeMethods.TokenPrivileges>());
        Assert.Equal(12, Marshal.OffsetOf<NativeMethods.TokenPrivileges>(nameof(NativeMethods.TokenPrivileges.Attributes)));
    }

    /// <remarks>
    /// The privilege is disabled first, because this process can inherit it enabled. A process that is not elevated does
    /// not hold it, so there the test checks that neither the result nor the token says it is enabled.
    /// </remarks>
    [Fact]
    public void ThePrivilegeIsEnabledExactlyWhenItIsReportedAsEnabled()
    {
        Assert.True(NativeMethods.OpenProcessToken(
            NativeMethods.GetCurrentProcess(), TokenAdjustPrivileges | TokenQuery, out var token));

        try
        {
            Assert.True(NativeMethods.LookupPrivilegeValue(null, "SeDebugPrivilege", out var luid));

            var disabled = new NativeMethods.TokenPrivileges { PrivilegeCount = 1, Privilege = luid, Attributes = 0 };
            Assert.True(NativeMethods.AdjustTokenPrivileges(token, false, ref disabled, 0, 0, 0));
            Assert.False(IsEnabled(token, luid));

            var reported = ProcessPrivileges.TryEnableDebugPrivilege(out _);

            Assert.Equal(reported, IsEnabled(token, luid));
        }
        finally
        {
            NativeMethods.CloseHandle(token);
        }
    }

    private static bool IsEnabled(nint token, NativeMethods.Luid luid)
    {
        var wanted = new PrivilegeSet { PrivilegeCount = 1, LowPart = luid.LowPart, HighPart = luid.HighPart };

        return PrivilegeCheck(token, ref wanted, out var enabled) ? enabled : throw new Win32Exception();
    }

    /// <summary>Represents <c>PRIVILEGE_SET</c> with a single privilege.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct PrivilegeSet
    {
        public uint PrivilegeCount;
        public uint Control;
        public uint LowPart;
        public int HighPart;
        public uint Attributes;
    }

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PrivilegeCheck(
        nint token,
        ref PrivilegeSet required,
        [MarshalAs(UnmanagedType.Bool)] out bool enabled);
}
