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
