using System.Runtime.InteropServices;

namespace Meadowlark.Foundation.Processes.Windows;

internal sealed class Win32Window : IWindow
{
    private readonly nint _handle;

    public Win32Window(nint handle)
    {
        _handle = handle;
    }

    /// <inheritdoc />
    public nint Handle => _handle;

    /// <inheritdoc />
    public WindowLayout GetLayout()
    {
        if (!NativeWindowMethods.GetWindowRect(_handle, out var window))
        {
            throw new InvalidOperationException(
                $"GetWindowRect failed for window 0x{_handle:X} (error {Marshal.GetLastWin32Error()}).");
        }

        if (!NativeWindowMethods.GetClientRect(_handle, out var client))
        {
            throw new InvalidOperationException(
                $"GetClientRect failed for window 0x{_handle:X} (error {Marshal.GetLastWin32Error()}).");
        }

        // The client rect is window-relative; its origin must be converted to screen
        // space, which is what input synthesis needs.
        var origin = new NativeWindowMethods.NativePoint { X = 0, Y = 0 };
        if (!NativeWindowMethods.ClientToScreen(_handle, ref origin))
        {
            throw new InvalidOperationException(
                $"ClientToScreen failed for window 0x{_handle:X} (error {Marshal.GetLastWin32Error()}).");
        }

        return new WindowLayout(
            WindowLeft: window.Left,
            WindowTop: window.Top,
            WindowWidth: window.Right - window.Left,
            WindowHeight: window.Bottom - window.Top,
            ClientLeft: origin.X,
            ClientTop: origin.Y,
            ClientWidth: client.Right - client.Left,
            ClientHeight: client.Bottom - client.Top);
    }

    /// <inheritdoc />
    public bool IsMinimized() => NativeWindowMethods.IsIconic(_handle);

    /// <inheritdoc />
    public bool Place(int left, int top, int width, int height, bool ignoreSizeLimits = false)
    {
        var flags = NativeWindowMethods.SwpNoZOrder | NativeWindowMethods.SwpNoActivate;

        if (ignoreSizeLimits)
        {
            // A window limits its size in answer to the message this flag withholds.
            flags |= NativeWindowMethods.SwpNoSendChanging;
        }

        return NativeWindowMethods.SetWindowPos(_handle, 0, left, top, width, height, flags);
    }

    /// <inheritdoc />
    public string GetTitle()
    {
        return NativeWindowMethods.GetWindowTitle(_handle);
    }

    /// <inheritdoc />
    public void BringToForeground()
    {
        if (IsMinimized())
        {
            NativeWindowMethods.ShowWindow(_handle, NativeWindowMethods.SwRestore);
        }

        NativeWindowMethods.SetForegroundWindow(_handle);
    }

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// Plain <see cref="NativeWindowMethods.SetForegroundWindow"/> is refused silently unless this process owns the foreground, so synthetic
    /// input would go nowhere.
    /// </para>
    /// <para>
    /// The documented workarounds below run in order of invasiveness: attaching to the target's input queue, then
    /// <c>SW_SHOW</c> plus an Alt press.
    /// </para>
    /// </remarks>
    public bool ForceForeground()
    {
        if (IsForeground())
        {
            return true;
        }

        if (IsMinimized())
        {
            NativeWindowMethods.ShowWindow(_handle, NativeWindowMethods.SwRestore);
        }

        NativeWindowMethods.SetForegroundWindow(_handle);

        if (IsForeground())
        {
            return true;
        }

        // Least invasive first: attaching the input queues is what actually lifts the
        // restriction, so it goes last.
        SendAltTap();
        NativeWindowMethods.SetForegroundWindow(_handle);

        if (IsForeground())
        {
            return true;
        }

        var thisThread = NativeWindowMethods.GetCurrentThreadId();
        var targetThread = NativeWindowMethods.GetWindowThreadProcessId(_handle, out _);

        if (targetThread == 0 || targetThread == thisThread)
        {
            return IsForeground();
        }

        if (!NativeWindowMethods.AttachThreadInput(thisThread, targetThread, doAttach: true))
        {
            return IsForeground();
        }

        try
        {
            NativeWindowMethods.ShowWindow(_handle, NativeWindowMethods.SwShow);
            NativeWindowMethods.SetForegroundWindow(_handle);
            NativeWindowMethods.BringWindowToTop(_handle);
        }
        finally
        {
            NativeWindowMethods.AttachThreadInput(thisThread, targetThread, doAttach: false);
        }

        return IsForeground();
    }

    /// <summary>
    /// Presses and releases Alt, which makes Windows treat this process as having had user input.
    /// </summary>
    /// <remarks>Alt alone rarely does anything, unlike a synthesized click into the window.</remarks>
    private static void SendAltTap()
    {
        const byte VirtualKeyMenu = 0x12;
        const uint KeyEventKeyUp = 0x0002;

        NativeWindowMethods.KeyboardEvent(VirtualKeyMenu, 0, 0, 0);
        NativeWindowMethods.KeyboardEvent(VirtualKeyMenu, 0, KeyEventKeyUp, 0);
    }

    /// <inheritdoc />
    public bool IsForeground() => NativeWindowMethods.GetForegroundWindow() == _handle;
}
