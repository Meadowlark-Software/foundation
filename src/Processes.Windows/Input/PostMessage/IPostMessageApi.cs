namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>Defines the Windows calls that posted input is made of.</summary>
/// <remarks>
/// Posted input implements <see cref="Processes.Input.IPointer"/> and <see cref="Processes.Input.IKeyboard"/> over this
/// interface, so a test can check the exact messages sent.
/// </remarks>
public interface IPostMessageApi
{
    /// <summary>Gets the position of the desktop cursor, in virtual-screen pixels.</summary>
    /// <exception cref="System.ComponentModel.Win32Exception">Windows cannot report the cursor position.</exception>
    DiscretePoint CursorPosition { get; }

    /// <summary>Gets the scan code for a virtual-key code, for a key message's <c>lParam</c>.</summary>
    /// <param name="virtualKey">The virtual-key code.</param>
    /// <returns>The scan code, or zero if the key has none.</returns>
    ushort ScanCode(int virtualKey);

    /// <summary>Converts a point from virtual-screen coordinates to a window's client coordinates.</summary>
    /// <param name="clientOrigin">The origin of the window's client area, in virtual-screen coordinates.</param>
    /// <param name="screen">The point, in virtual-screen coordinates.</param>
    /// <returns>The point, in client coordinates.</returns>
    DiscretePoint ToClient(DiscretePoint clientOrigin, DiscretePoint screen);

    /// <summary>Posts a message to a window's queue.</summary>
    /// <param name="window">The target window's handle.</param>
    /// <param name="message">The <c>WM_*</c> message.</param>
    /// <param name="wParam">The message's <c>wParam</c>.</param>
    /// <param name="lParam">The message's <c>lParam</c>.</param>
    /// <param name="what">A description of the message, for the exception message if Windows refuses it.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="window"/> is zero.</exception>
    /// <exception cref="System.ComponentModel.Win32Exception">Windows refuses the message.</exception>
    /// <remarks>
    /// A return does not mean the message was delivered: Windows silently drops a message posted to a process at a
    /// higher integrity level.
    /// </remarks>
    void Post(nint window, uint message, nint wParam, nint lParam, string what);

    /// <summary>Sends a message to a window and waits, for a limited time, for the window to process it.</summary>
    /// <param name="window">The target window's handle.</param>
    /// <param name="message">The <c>WM_*</c> message.</param>
    /// <param name="wParam">The message's <c>wParam</c>.</param>
    /// <param name="lParam">The message's <c>lParam</c>.</param>
    /// <param name="what">A description of the message, for an exception message.</param>
    /// <returns>The message's result, and whether the window answered before the timeout.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="window"/> is zero.</exception>
    /// <remarks>A timeout is returned, not thrown.</remarks>
    (nint Result, bool Answered) Send(nint window, uint message, nint wParam, nint lParam, string what);
}
