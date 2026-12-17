namespace Meadowlark.Foundation.Processes;

/// <summary>Provides access to a window of another process.</summary>
public interface IWindow
{
    /// <summary>Gets the window's handle, for a caller that addresses the window directly, such as to post it a message.</summary>
    nint Handle { get; }

    /// <summary>Gets the bounds of the window and its client area, in virtual-screen pixels.</summary>
    /// <returns>The window's layout.</returns>
    /// <exception cref="InvalidOperationException">An operating system query failed; no partial layout is returned.</exception>
    /// <remarks>A minimized window's layout is not where it would be shown; check <see cref="IsMinimized"/> before sending input.</remarks>
    WindowLayout GetLayout();

    /// <summary>Determines whether the window is minimized.</summary>
    /// <returns><see langword="true"/> if the window is minimized; otherwise, <see langword="false"/>.</returns>
    bool IsMinimized();

    /// <summary>Moves and sizes the window without activating it or changing its order among the others.</summary>
    /// <param name="left">The window's left edge, in virtual-screen pixels.</param>
    /// <param name="top">The window's top edge, in virtual-screen pixels.</param>
    /// <param name="width">The window's outer width, its frame included.</param>
    /// <param name="height">The window's outer height, its frame included.</param>
    /// <param name="ignoreSizeLimits">
    /// <see langword="true"/> to place the window without asking it for its size limits, which can limit it to the
    /// screen's size; otherwise, <see langword="false"/>.
    /// </param>
    /// <returns><see langword="true"/> if the operating system accepted the request; otherwise, <see langword="false"/>.</returns>
    /// <remarks>Call <see cref="GetLayout"/> afterward to see the size the window took.</remarks>
    bool Place(int left, int top, int width, int height, bool ignoreSizeLimits = false);

    /// <summary>Gets the window's title.</summary>
    /// <returns>The window's title, or an empty string if it has none.</returns>
    string GetTitle();

    /// <summary>Brings the window to the foreground.</summary>
    /// <remarks>Call it before sending input.</remarks>
    void BringToForeground();

    /// <summary>Brings the window to the foreground, working around the operating system's focus-stealing restriction.</summary>
    /// <returns><see langword="true"/> if the window is in the foreground afterward; otherwise, <see langword="false"/>.</returns>
    bool ForceForeground();

    /// <summary>Determines whether the window is in the foreground.</summary>
    /// <returns><see langword="true"/> if the window is the foreground window; otherwise, <see langword="false"/>.</returns>
    bool IsForeground();
}
