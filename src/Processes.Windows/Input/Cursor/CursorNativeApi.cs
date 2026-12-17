using System.Runtime.InteropServices;

namespace Meadowlark.Foundation.Processes.Windows.Input.Cursor;

/// <summary>Provides the <c>user32</c> cursor functions that <see cref="SetCursorPosCursorMover"/> calls.</summary>
/// <remarks>Each input mechanism declares its own functions, so a change to one cannot affect another.</remarks>
internal static partial class CursorNativeApi
{
    /// <summary>Moves the cursor to a position in virtual-screen pixels, without an input event.</summary>
    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetCursorPos(int x, int y);

    /// <summary>Gets the cursor's position, in virtual-screen pixels.</summary>
    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetCursorPos(out NativePoint point);

    [StructLayout(LayoutKind.Sequential)]
    public struct NativePoint
    {
        public int X;

        public int Y;
    }
}
