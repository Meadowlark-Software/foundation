using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Meadowlark.Foundation.Processes.Windows;

/// <summary>Enables <c>SeDebugPrivilege</c> for this process, so that <c>OpenProcess</c> can open an elevated target.</summary>
/// <remarks>It is called only after Windows denies access, and changes only this process's token.</remarks>
internal static class ProcessPrivileges
{
    private const uint TokenAdjustPrivileges = 0x0020;
    private const uint TokenQuery = 0x0008;

    /// <summary>The privilege that lets a debugger open any process.</summary>
    private const string DebugPrivilege = "SeDebugPrivilege";

    /// <summary>Tries to enable the debug privilege for this process's token.</summary>
    /// <param name="note">A sentence that says what happened, whether or not the privilege was granted.</param>
    /// <returns><see langword="true"/> if Windows reported the privilege as enabled; otherwise, <see langword="false"/>.</returns>
    public static bool TryEnableDebugPrivilege(out string note)
    {
        var process = NativeMethods.GetCurrentProcess();

        if (!NativeMethods.OpenProcessToken(process, TokenAdjustPrivileges | TokenQuery, out var token))
        {
            var error = Marshal.GetLastPInvokeError();
            note = $"Opening this process's token failed ({new Win32Exception(error).Message}), so " +
                   $"{DebugPrivilege} could not be requested.";
            return false;
        }

        try
        {
            if (!NativeMethods.LookupPrivilegeValue(null, DebugPrivilege, out var luid))
            {
                var error = Marshal.GetLastPInvokeError();
                note = $"Looking up {DebugPrivilege} failed ({new Win32Exception(error).Message}).";
                return false;
            }

            var state = new NativeMethods.TokenPrivileges
            {
                PrivilegeCount = 1,
                Privilege = luid,
                Attributes = NativeMethods.PrivilegeEnabled,
            };

            // The buffer length is zero because the previous state is not requested.
            if (!NativeMethods.AdjustTokenPrivileges(token, false, ref state, 0, 0, 0))
            {
                var error = Marshal.GetLastPInvokeError();
                note = $"Adjusting this process's token failed ({new Win32Exception(error).Message}), so " +
                       $"{DebugPrivilege} is not held.";
                return false;
            }

            // AdjustTokenPrivileges reports success even if it grants nothing; only the last error says so.
            var lastError = Marshal.GetLastPInvokeError();

            if (lastError == NativeMethods.ErrorNotAllAssigned)
            {
                note = $"{DebugPrivilege} was not granted, because this process is not elevated. Run it elevated to " +
                       "read an elevated target.";
                return false;
            }

            note = $"{DebugPrivilege} was enabled after OpenProcess reported ERROR_ACCESS_DENIED.";
            return true;
        }
        finally
        {
            NativeMethods.CloseHandle(token);
        }
    }
}
