namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>
/// The <c>WM_*</c> values and message parameters a posted input message carries.
/// </summary>
internal static class PostMessageConstants
{
    /// <summary>Mouse moved over the client area; the point is <c>lParam</c>, in client pixels.</summary>
    public const uint MouseMove = 0x0200;

    /// <summary>Left button pressed. <c>wParam</c> carries <see cref="MkLeftButton"/>.</summary>
    public const uint LeftButtonDown = 0x0201;

    /// <summary>Left button released. <c>wParam</c> is zero: no button is down afterwards.</summary>
    public const uint LeftButtonUp = 0x0202;

    /// <summary>Right button pressed. <c>wParam</c> carries <see cref="MkRightButton"/>.</summary>
    public const uint RightButtonDown = 0x0204;

    /// <summary>Right button released.</summary>
    public const uint RightButtonUp = 0x0205;

    /// <summary>Key pressed. <c>wParam</c> is the virtual-key code and <c>lParam</c> the repeat data.</summary>
    public const uint KeyDown = 0x0100;

    /// <summary>Key released, with the transition bit set in <c>lParam</c>.</summary>
    public const uint KeyUp = 0x0101;

    /// <summary>The button-state bit <c>wParam</c> carries while the left button is down.</summary>
    /// <remarks>
    /// Kept as <see cref="int"/> rather than <c>nint</c> so that it is a genuine constant: the
    /// message parameters are <c>nint</c>, and the implicit conversion widens this at the call site.
    /// </remarks>
    public const int MkLeftButton = 0x0001;

    /// <summary>The button-state bit <c>wParam</c> carries while the right button is down.</summary>
    /// <remarks>
    /// <c>MK_RBUTTON</c>: what a <c>WM_MOUSEMOVE</c> during a right-button drag has to carry (see
    /// <see cref="MkLeftButton"/>).
    /// </remarks>
    public const int MkRightButton = 0x0002;

    /// <summary>The modifier-state bit <c>wParam</c> carries while Control is held.</summary>
    /// <remarks>
    /// The only way a posted click carries a modifier: a posted <c>WM_KEYDOWN</c> updates no key state, but a mouse message's
    /// <c>wParam</c> carries modifier bits.
    /// </remarks>
    public const int MkControl = 0x0008;

    /// <summary><c>MK_SHIFT</c>: the Shift key is down.</summary>
    public const int MkShift = 0x0004;

    /// <summary>Asks a window what it is under a point: the message that decides whether it is hovered.</summary>
    /// <remarks>
    /// Its <c>lParam</c> is in screen pixels, unlike the mouse messages' client pixels.
    /// </remarks>
    public const uint HitTest = 0x0084;

    /// <summary>Tells a window to set the cursor for a hit-test code: the second half of being hovered.</summary>
    public const uint SetCursor = 0x0020;

    /// <summary><c>SMTO_ABORTIFHUNG</c>: give up on a window Windows already believes is not responding.</summary>
    public const uint SmtoAbortIfHung = 0x0002;

    /// <summary>
    /// How long a synchronous send waits before it is reported as unanswered, in milliseconds.
    /// </summary>
    /// <remarks>A pumping window answers in microseconds; this separates a reading from a hang.</remarks>
    public const uint SendTimeoutMilliseconds = 250;

    /// <summary><c>HTCLIENT</c>: the hit-test answer that means the point is in the client area.</summary>
    public const int HtClient = 1;
}
