using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>Implements <see cref="IPostMessageApi"/> with <c>PostMessageW</c> and <c>SendMessageTimeoutW</c>.</summary>
internal sealed class PostMessageApi : IPostMessageApi
{
    /// <inheritdoc />
    public DiscretePoint CursorPosition =>
        PostMessageNativeApi.GetCursorPos(out var point)
            ? new DiscretePoint(point.X, point.Y)
            : throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                "GetCursorPos could not read the cursor's position.");

    /// <inheritdoc />
    public ushort ScanCode(int virtualKey) =>
        (ushort)PostMessageNativeApi.MapVirtualKey((uint)virtualKey, PostMessageNativeApi.MapvkVkToVsc);

    /// <inheritdoc />
    public DiscretePoint ToClient(DiscretePoint clientOrigin, DiscretePoint screen) =>
        new(screen.X - clientOrigin.X, screen.Y - clientOrigin.Y);

    /// <inheritdoc />
    public void Post(nint window, uint message, nint wParam, nint lParam, string what)
    {
        // PostMessage does not fail for a zero handle: it posts to this thread's own queue.
        if (window == 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(window),
                "The window handle must not be zero.");
        }

        if (PostMessageNativeApi.PostMessage(window, message, wParam, lParam))
        {
            return;
        }

        throw new Win32Exception(
            Marshal.GetLastWin32Error(),
            $"Windows refused to post message 0x{message:X4} for {what}.");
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
                "The window handle must not be zero.");
        }

        var sent = PostMessageNativeApi.SendMessageTimeout(
            window,
            message,
            wParam,
            lParam,
            PostMessageConstants.SmtoAbortIfHung,
            PostMessageConstants.SendTimeoutMilliseconds,
            out var result);

        // Zero means a timeout or a failure. Both are reported as unanswered, so that the caller can report a hung
        // target.
        return (result, sent != 0);
    }
}
