using System.Runtime.InteropServices;

namespace Meadowlark.Foundation.Processes.Windows.Tests;

/// <summary>Tests placing and minimizing a window of this test process.</summary>
/// <remarks>
/// Each test creates and uses its window in one synchronous method. Windows calls a window on the thread that created it,
/// so a call from another thread would wait for messages that nothing here reads.
/// </remarks>
public sealed partial class WindowPlacementTests
{
    private const int MinimizeWithoutActivating = 7;
    private const int RestoreWithoutActivating = 4;

    [Fact]
    public void AWindowIsMovedResizedAndPutBack()
    {
        using var made = new OwnWindow();
        var window = new Win32Window(made.Handle);
        var before = window.GetLayout();

        Assert.True(window.Place(60, 70, 500, 400));
        Assert.Equal((60, 70, 500, 400), Bounds(window.GetLayout()));

        Assert.True(window.Place(before.WindowLeft, before.WindowTop, before.WindowWidth, before.WindowHeight));
        Assert.Equal(before, window.GetLayout());
    }

    [Fact]
    public void AWindowLimitsItsSizeUnlessItsLimitsAreIgnored()
    {
        using var made = new OwnWindow();
        var window = new Win32Window(made.Handle);
        const int LargerThanAnyScreen = 20_000;

        Assert.True(window.Place(0, 0, 500, LargerThanAnyScreen));
        Assert.InRange(window.GetLayout().WindowHeight, 1, LargerThanAnyScreen - 1);

        Assert.True(window.Place(0, 0, 500, LargerThanAnyScreen, ignoreSizeLimits: true));
        Assert.Equal(LargerThanAnyScreen, window.GetLayout().WindowHeight);
    }

    [Fact]
    public void AWindowIsMinimizedUntilItIsRestored()
    {
        using var made = new OwnWindow();
        var window = new Win32Window(made.Handle);

        Assert.False(window.IsMinimized());

        ShowWindow(made.Handle, MinimizeWithoutActivating);
        Assert.True(window.IsMinimized());

        ShowWindow(made.Handle, RestoreWithoutActivating);
        Assert.False(window.IsMinimized());
    }

    [Fact]
    public void PlacingAWindowThatIsGoneIsRefused()
    {
        nint handle;

        using (var made = new OwnWindow())
        {
            handle = made.Handle;
        }

        Assert.False(new Win32Window(handle).Place(0, 0, 500, 400));
    }

    private static (int Left, int Top, int Width, int Height) Bounds(WindowLayout layout) =>
        (layout.WindowLeft, layout.WindowTop, layout.WindowWidth, layout.WindowHeight);

    /// <summary>Represents a window whose title bar and resizable frame make it limit its size.</summary>
    private sealed class OwnWindow : IDisposable
    {
        private const uint OverlappedWindow = 0x00CF0000;

        public OwnWindow()
        {
            Handle = CreateWindowEx(0, "STATIC", "Placement test", OverlappedWindow, 10, 20, 300, 200, 0, 0, 0, 0);
            Assert.NotEqual(0, Handle);
        }

        public nint Handle { get; }

        public void Dispose() => DestroyWindow(Handle);
    }

    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateWindowEx(
        uint extendedStyle,
        string className,
        string title,
        uint style,
        int x,
        int y,
        int width,
        int height,
        nint parent,
        nint menu,
        nint instance,
        nint parameter);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(nint handle);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(nint handle, int command);
}
