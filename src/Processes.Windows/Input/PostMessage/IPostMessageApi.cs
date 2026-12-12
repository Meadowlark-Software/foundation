namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>
/// The Windows calls a posted message is made of, behind an interface so that the two transports
/// above it can be constructed and substituted without a window.
/// </summary>
/// <remarks>
/// A third transport implements <see cref="Processes.Input.IPointer"/> and <see cref="Processes.Input.IKeyboard"/>, not this. An interface so a test can
/// assert the exact message sequence, the only evidence available.
/// </remarks>
public interface IPostMessageApi
{
    /// <summary>The cursor's position, as the OS reports it.</summary>
    /// <remarks>
    /// Synchronous for <see cref="SendInput.ISendInputApi.CursorPosition"/>'s reason — a getter cannot
    /// await. It is the only position this transport can <i>read</i>: a posted message carries a
    /// position but never observes one (see <see cref="PostMessagePointer.GetPosition"/>).
    /// </remarks>
    DiscretePoint CursorPosition { get; }

    /// <summary>The scan code for a virtual-key code, for the key messages' <c>lParam</c>.</summary>
    ushort ScanCode(int virtualKey);

    /// <summary>Converts a virtual-screen point into a window's client space.</summary>
    /// <param name="clientOrigin">The client area's own origin in virtual-screen coordinates.</param>
    /// <param name="screen">A point in virtual-screen coordinates.</param>
    /// <remarks>
    /// The origin is a parameter so this and <see cref="IWindow"/> cannot disagree about the client area.
    /// </remarks>
    DiscretePoint ToClient(DiscretePoint clientOrigin, DiscretePoint screen);

    /// <summary>Posts one message, or throws naming what was refused.</summary>
    /// <param name="window">The target window.</param>
    /// <param name="message">A <c>WM_*</c> value.</param>
    /// <param name="wParam">The message's <c>wParam</c>.</param>
    /// <param name="lParam">The message's <c>lParam</c>.</param>
    /// <param name="what">How the message is described if the OS refuses it.</param>
    /// <remarks>
    /// A return does not mean delivery: UIPI silently drops a posted message to a higher-integrity process. Judge the
    /// transport by what the world did.
    /// </remarks>
    void Post(nint window, uint message, nint wParam, nint lParam, string what);

    /// <summary>
    /// Sends one message and waits for the window procedure to return, or reports that it did not.
    /// </summary>
    /// <param name="window">The target window.</param>
    /// <param name="message">A <c>WM_*</c> value.</param>
    /// <param name="wParam">The message's <c>wParam</c>.</param>
    /// <param name="lParam">The message's <c>lParam</c>.</param>
    /// <param name="what">How the message is described if it is not delivered.</param>
    /// <returns>The message's result, and whether the window answered inside the timeout.</returns>
    /// <remarks>
    /// <c>WM_NCHITTEST</c> and <c>WM_SETCURSOR</c> ask a question, which a posted message cannot. The wait is bounded so an
    /// unpumped window cannot block the sender, and a timeout is reported rather than assumed.
    /// </remarks>
    (nint Result, bool Answered) Send(nint window, uint message, nint wParam, nint lParam, string what);
}
