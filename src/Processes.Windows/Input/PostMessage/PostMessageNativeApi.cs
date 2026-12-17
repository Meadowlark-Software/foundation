using System.Runtime.InteropServices;

namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>Provides the <c>user32</c> functions that posted input calls.</summary>
internal static partial class PostMessageNativeApi
{
    /// <summary>Posts a message to a window's queue.</summary>
    /// <remarks>A <see langword="true"/> return does not mean Windows delivered the message.</remarks>
    [LibraryImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool PostMessage(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetCursorPos(out NativePoint point);

    /// <summary>Maps a virtual-key code to a scan code, for a key message's <c>lParam</c>.</summary>
    [LibraryImport("user32.dll", EntryPoint = "MapVirtualKeyW", SetLastError = true)]
    public static partial uint MapVirtualKey(uint code, uint mapType);

    /// <summary>Sends a message to a window and waits, for a limited time, for the window to process it.</summary>
    /// <remarks>Used instead of <c>SendMessageW</c>, which does not return if the window is not processing messages.</remarks>
    [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW", SetLastError = true)]
    public static partial nint SendMessageTimeout(
        nint window,
        uint message,
        nint wParam,
        nint lParam,
        uint flags,
        uint timeoutMilliseconds,
        out nint result);

    /// <summary><c>MAPVK_VK_TO_VSC</c>: maps a virtual-key code to a scan code.</summary>
    public const uint MapvkVkToVsc = 0;

    [StructLayout(LayoutKind.Sequential)]
    public struct NativePoint
    {
        public int X;

        public int Y;
    }
}
