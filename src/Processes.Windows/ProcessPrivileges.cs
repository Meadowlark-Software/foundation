using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Meadowlark.Foundation.Processes.Windows;

/// <summary>
/// Enables <c>SeDebugPrivilege</c> on <i>this</i> process, and only when a caller has already been
/// refused.
/// </summary>
/// <remarks>Adjusts only this process's token, so <c>OpenProcess</c> can reach an elevated target.</remarks>
internal static class ProcessPrivileges
{
    private const uint TokenAdjustPrivileges = 0x0020;
    private const uint TokenQuery = 0x0008;

    /// <summary>The privilege a debugger holds, which is what lifts the refusal.</summary>
    private const string DebugPrivilege = "SeDebugPrivilege";

    /// <summary>Whether the token now holds the privilege, with a sentence saying what happened either way.</summary>
    /// <param name="note">What to report, whether or not the privilege was granted.</param>
    public static bool TryEnableDebugPrivilege(out string note)
    {
        var process = NativeMethods.GetCurrentProcess();

        if (!NativeMethods.OpenProcessToken(process, TokenAdjustPrivileges | TokenQuery, out var token))
        {
            var error = Marshal.GetLastPInvokeError();
            note = $"Opening this process's own token failed ({new Win32Exception(error).Message}), so " +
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

            var state = new NativeMethods.TokenPrivileges { PrivilegeCount = 1, Privileges = luid };

            // No previous state is asked for, which is why the buffer length is zero.
            if (!NativeMethods.AdjustTokenPrivileges(token, false, ref state, 0, 0, 0))
            {
                var error = Marshal.GetLastPInvokeError();
                note = $"Adjusting this process's token failed ({new Win32Exception(error).Message}), so " +
                       $"{DebugPrivilege} is not held.";
                return false;
            }

            // AdjustTokenPrivileges reports success when it grants nothing and puts the reason in the
            // last error, so that error is what the check below reads.
            var lastError = Marshal.GetLastPInvokeError();

            if (lastError == NativeMethods.ErrorNotAllAssigned)
            {
                note = $"{DebugPrivilege} exists but was not granted, which means this process is not " +
                       "elevated. Run from an elevated shell to read a target that is.";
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
