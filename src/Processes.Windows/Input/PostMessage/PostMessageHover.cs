using System.Globalization;
using Meadowlark.Foundation.Processes;

namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>
/// Tells a window it is under the mouse, which is a different claim from moving the cursor.
/// </summary>
/// <remarks>
/// <para>
/// Separate from <c>PostMessagePointer.MoveTo</c> so a reading can be attributed to hover rather than the move.
/// </para>
/// <para>
/// The hit test uses screen pixels and the move client pixels,
/// and <c>WM_SETCURSOR</c>'s <c>wParam</c> is the target's own window handle.
/// </para>
/// <para>
/// An unanswered send is returned, not thrown: a hung target is a reading, not a transport failure.
/// </para>
/// </remarks>
public sealed class PostMessageHover
{
    private readonly IWindow _window;

    private readonly DiscretePoint _clientOrigin;
    private readonly IPostMessageApi _api;

    /// <summary>Creates the hover pair for one window.</summary>
    /// <param name="window">The window to send to.</param>
    /// <param name="api">Sends the messages.</param>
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

    /// <summary>
    /// Asks the window about a point, tells it to set its cursor for the answer, and posts the move.
    /// </summary>
    /// <param name="screen">The point the mouse should appear to be at, in virtual-screen pixels.</param>
    /// <returns>Whether both synchronous messages were answered inside the bound.</returns>
    /// <remarks>
    /// Continues on any hit-test answer, not only <c>HTCLIENT</c>.
    /// </remarks>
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

    /// <summary>How the hit-test answer reads in a log, so a negative names it rather than implying delivery.</summary>
    /// <param name="hitTest">What the window answered.</param>
    public static string DescribeHitTest(nint hitTest) =>
        (int)hitTest == PostMessageConstants.HtClient
            ? $"HTCLIENT ({PostMessageConstants.HtClient}) — the window says the point is its client area"
            : string.Format(
                CultureInfo.InvariantCulture,
                "0x{0:X} — not HTCLIENT, so the window does not consider that point to be over its client area",
                (long)hitTest);
}
