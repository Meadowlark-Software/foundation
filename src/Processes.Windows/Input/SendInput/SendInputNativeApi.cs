using System.Runtime.InteropServices;

namespace Meadowlark.Foundation.Processes.Windows.Input.SendInput;

/// <summary>Provides the <c>user32</c> functions and structures that injected input uses.</summary>
internal static partial class SendInputNativeApi
{
    public const uint MapvkVkToVsc = 0;

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetCursorPos(out NativePoint point);

    [LibraryImport("user32.dll", SetLastError = true)]
    public static partial uint SendInput(uint count, [In] Input[] inputs, int size);

    [LibraryImport("user32.dll")]
    internal static partial int GetSystemMetrics(int index);

    // The generator's default name mangling does not cover this one: user32 exports
    // MapVirtualKeyW and MapVirtualKeyA, and LibraryImport looks for the literal name.
    [LibraryImport("user32.dll", EntryPoint = "MapVirtualKeyW", SetLastError = true)]
    public static partial uint MapVirtualKey(uint code, uint mapType);

    [StructLayout(LayoutKind.Sequential)]
    public struct Input
    {
        public uint Type;

        public InputUnion Union;
    }

    /// <summary>Represents the union in <c>INPUT</c>, sized for its largest member.</summary>
    /// <remarks>On x64, <c>KEYBDINPUT</c> is 24 bytes and <c>MOUSEINPUT</c> is 32, so the union is 32 bytes.</remarks>
    [StructLayout(LayoutKind.Explicit, Size = 32)]
    public struct InputUnion
    {
        [FieldOffset(0)]
        public MouseInput Mouse;

        [FieldOffset(0)]
        public KeyboardInput Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MouseInput
    {
        public int X;

        public int Y;

        public uint MouseData;

        public uint Flags;

        public uint Time;

        public nint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KeyboardInput
    {
        public ushort VirtualKey;

        public ushort ScanCode;

        public uint Flags;

        public uint Time;

        public nint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct NativePoint
    {
        public int X;

        public int Y;
    }
}
