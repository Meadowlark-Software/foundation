namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>Provides the <c>WM_*</c> messages and parameter values that posted input uses.</summary>
internal static class PostMessageConstants
{
    /// <summary><c>WM_MOUSEMOVE</c>: the mouse moved; <c>lParam</c> is the point, in client pixels.</summary>
    public const uint MouseMove = 0x0200;

    /// <summary><c>WM_LBUTTONDOWN</c>: the left button was pressed; <c>wParam</c> includes <see cref="MkLeftButton"/>.</summary>
    public const uint LeftButtonDown = 0x0201;

    /// <summary><c>WM_LBUTTONUP</c>: the left button was released; <c>wParam</c> is zero, because no button is down.</summary>
    public const uint LeftButtonUp = 0x0202;

    /// <summary><c>WM_RBUTTONDOWN</c>: the right button was pressed; <c>wParam</c> includes <see cref="MkRightButton"/>.</summary>
    public const uint RightButtonDown = 0x0204;

    /// <summary><c>WM_RBUTTONUP</c>: the right button was released.</summary>
    public const uint RightButtonUp = 0x0205;

    /// <summary><c>WM_KEYDOWN</c>: a key was pressed; <c>wParam</c> is the virtual-key code.</summary>
    public const uint KeyDown = 0x0100;

    /// <summary><c>WM_KEYUP</c>: a key was released; <c>lParam</c> has the transition bit set.</summary>
    public const uint KeyUp = 0x0101;

    /// <summary><c>MK_LBUTTON</c>: the left button is down.</summary>
    /// <remarks>An <see cref="int"/>, not <c>nint</c>, so that it can be a constant; it widens at the call site.</remarks>
    public const int MkLeftButton = 0x0001;

    /// <summary><c>MK_RBUTTON</c>: the right button is down.</summary>
    public const int MkRightButton = 0x0002;

    /// <summary><c>MK_CONTROL</c>: the Ctrl key is down.</summary>
    /// <remarks>A posted click carries its modifiers only in these bits, because a posted key message sets no key state.</remarks>
    public const int MkControl = 0x0008;

    /// <summary><c>MK_SHIFT</c>: the Shift key is down.</summary>
    public const int MkShift = 0x0004;

    /// <summary><c>WM_NCHITTEST</c>: asks a window which part of it is at a point.</summary>
    /// <remarks>Its <c>lParam</c> is in screen pixels, unlike the mouse messages' client pixels.</remarks>
    public const uint HitTest = 0x0084;

    /// <summary><c>WM_SETCURSOR</c>: tells a window to set the cursor for a hit-test result.</summary>
    public const uint SetCursor = 0x0020;

    /// <summary><c>SMTO_ABORTIFHUNG</c>: returns immediately if Windows considers the window not responding.</summary>
    public const uint SmtoAbortIfHung = 0x0002;

    /// <summary>The time, in milliseconds, a sent message waits before it is reported as unanswered.</summary>
    public const uint SendTimeoutMilliseconds = 250;

    /// <summary><c>HTCLIENT</c>: the hit-test result for a point in the client area.</summary>
    public const int HtClient = 1;
}
