using System.Globalization;

namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>Provides a method that sends a window the messages that say the mouse is over it.</summary>
/// <remarks>An unanswered message is returned, not thrown.</remarks>
public sealed class PostMessageHover
{
    private readonly IWindow _window;

    private readonly DiscretePoint _clientOrigin;
    private readonly IPostMessageApi _api;

    /// <summary>Initializes a new instance of the <see cref="PostMessageHover"/> class for a window.</summary>
    /// <param name="window">The window to send the messages to.</param>
    /// <param name="api">The API that sends the messages.</param>
    /// <exception cref="ArgumentOutOfRangeException">The handle of <paramref name="window"/> is zero.</exception>
    public PostMessageHover(IWindow window, IPostMessageApi api)
    {
        if (window.Handle == 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(window),
                "Telling a window it is hovered needs a window; this handle is zero.");
        }

        _window = window;
        _clientOrigin = new DiscretePoint(window.GetLayout().ClientLeft, window.GetLayout().ClientTop);
        _api = api;
    }

    /// <summary>Sends <c>WM_NCHITTEST</c> and <c>WM_SETCURSOR</c> for a point, then posts <c>WM_MOUSEMOVE</c> to it.</summary>
    /// <param name="screen">The point the mouse appears to be at, in virtual-screen pixels.</param>
    /// <returns>
    /// Whether the window answered both sent messages before the timeout, and the hit-test result.
    /// </returns>
    /// <remarks>The move is posted whatever the hit-test result.</remarks>
    public (bool Answered, nint HitTest) Hover(DiscretePoint screen)
    {
        var point = PostMessageParameters.Point(screen);

        // WM_NCHITTEST's lParam is in screen pixels, which is exactly the space the caller is already in.
        var (hitTest, hitAnswered) = _api.Send(
            _window.Handle,
            PostMessageConstants.HitTest,
            0,
            point,
            $"a hit test at ({screen.X},{screen.Y})");

        // WM_SETCURSOR's lParam packs the hit-test code in its low word and the mouse message that would follow in
        // its high word — the documented layout, and not the same packing as a point.
        var setCursor = unchecked((nint)((PostMessageConstants.MouseMove << 16) | PostMessageConstants.HtClient));

        var (_, cursorAnswered) = _api.Send(
            _window.Handle,
            PostMessageConstants.SetCursor,
            _window.Handle,
            setCursor,
            "a set-cursor for the client area");

        // The move last, and in client pixels, which is what WM_MOUSEMOVE documents. It is posted rather than sent
        // because a move is not a question.
        var client = _api.ToClient(_clientOrigin, screen);

        _api.Post(
            _window.Handle,
            PostMessageConstants.MouseMove,
            0,
            PostMessageParameters.Point(client),
            $"a move to ({screen.X},{screen.Y})");

        return (hitAnswered && cursorAnswered, hitTest);
    }

    /// <summary>Describes a hit-test result, for a log.</summary>
    /// <param name="hitTest">The result of <c>WM_NCHITTEST</c>.</param>
    /// <returns>A description that says whether the result is <c>HTCLIENT</c>.</returns>
    public static string DescribeHitTest(nint hitTest) =>
        (int)hitTest == PostMessageConstants.HtClient
            ? $"HTCLIENT ({PostMessageConstants.HtClient}) — the window says the point is its client area"
            : string.Format(
                CultureInfo.InvariantCulture,
                "0x{0:X} — not HTCLIENT, so the window does not consider that point to be over its client area",
                (long)hitTest);
}
