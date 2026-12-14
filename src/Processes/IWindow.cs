namespace Meadowlark.Foundation.Processes;

/// <summary>A window of another process.</summary>
public interface IWindow
{
    /// <summary>The window's own handle.</summary>
    /// <remarks>
    /// Exposed because a caller addressing the window directly — a posted message takes an HWND — needs it,
    /// and a caller that already has a handle does not need this interface.
    /// </remarks>
    nint Handle { get; }

    /// <summary>
    /// Window and client geometry in screen space: the window's bounds, the client area's bounds,
    /// and the client area's screen-space origin.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// A Win32 query failed, naming the call and the error. A partial layout would be a plausible
    /// wrong answer, so there is none.
    /// </exception>
    WindowLayout GetLayout();

    /// <summary>Whether the window is minimized, when its layout is not where it would be shown.</summary>
    bool IsMinimized();

    /// <summary>Moves and sizes the window without activating it or changing its order among the others.</summary>
    /// <param name="left">The window's left edge, in virtual-screen pixels.</param>
    /// <param name="top">The window's top edge, in virtual-screen pixels.</param>
    /// <param name="width">The window's outer width, its frame included.</param>
    /// <param name="height">The window's outer height, its frame included.</param>
    /// <param name="ignoreSizeLimits">
    /// Whether to place it without first asking the window, which can limit its size, such as to the screen's.
    /// </param>
    /// <returns>Whether Windows accepted the request. Read the layout again to see what size the window took.</returns>
    bool Place(int left, int top, int width, int height, bool ignoreSizeLimits = false);

    /// <summary>The window's title, or an empty string when it has none.</summary>
    string GetTitle();

    /// <summary>Brings the window to the foreground. Required before synthesising input.</summary>
    void BringToForeground();

    /// <summary>
    /// Brings the window to the foreground, working around Windows' focus-stealing restriction.
    /// </summary>
    /// <returns>Whether the window is foreground afterwards.</returns>
    bool ForceForeground();

    /// <summary>Whether this is the current foreground window.</summary>
    bool IsForeground();
}
