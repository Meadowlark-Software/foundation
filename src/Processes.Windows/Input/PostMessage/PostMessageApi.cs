using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>
/// The Windows implementation of <see cref="IPostMessageApi"/>: one <c>PostMessageW</c> per event,
/// and a failure naming what was refused when the OS will not queue it.
/// </summary>
internal sealed class PostMessageApi : IPostMessageApi
{
    /// <inheritdoc />
    public DiscretePoint CursorPosition =>
        PostMessageNativeApi.GetCursorPos(out var point)
            ? new DiscretePoint(point.X, point.Y)
            : throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                "GetCursorPos failed; the cursor's position is unknown.");

    /// <inheritdoc />
    public ushort ScanCode(int virtualKey) =>
        (ushort)PostMessageNativeApi.MapVirtualKey((uint)virtualKey, PostMessageNativeApi.MapvkVkToVsc);

    /// <inheritdoc />
    public DiscretePoint ToClient(DiscretePoint clientOrigin, DiscretePoint screen) =>
        new(screen.X - clientOrigin.X, screen.Y - clientOrigin.Y);

    /// <inheritdoc />
    public void Post(nint window, uint message, nint wParam, nint lParam, string what)
    {
        // A zero handle is not a window that refused the message, it is no window at all; failing here
        // keeps the Win32Exception below meaning what it says.
        if (window == 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(window),
                "A posted message needs a window; this handle is zero.");
        }

        if (PostMessageNativeApi.PostMessage(window, message, wParam, lParam))
        {
            return;
        }

        throw new Win32Exception(
            Marshal.GetLastWin32Error(),
            $"PostMessage(0x{message:X4}) for {what} was refused; the message never entered the window's queue. " +
            "Note that the opposite is not evidence: a message UIPI drops is reported as delivered.");
    }

    /// <inheritdoc />
    public (nint Result, bool Answered) Send(
        nint window,
        uint message,
        nint wParam,
        nint lParam,
        string what)
    {
        if (window == 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(window),
                "A sent message needs a window; this handle is zero.");
        }

        var sent = PostMessageNativeApi.SendMessageTimeout(
            window,
            message,
            wParam,
            lParam,
            PostMessageConstants.SmtoAbortIfHung,
            PostMessageConstants.SendTimeoutMilliseconds,
            out var result);

        // A zero return means the window did not answer inside the bound, and it is reported rather than thrown:
        // a hung target is a reading the caller reports. GetLastError is not consulted because
        // SendMessageTimeout's own contract makes the zero return the answer.
        return (result, sent != 0);
    }
}
