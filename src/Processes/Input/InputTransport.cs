namespace Meadowlark.Foundation.Processes.Input;

/// <summary>Which mechanism carries a pointer and a keyboard to the target.</summary>
/// <remarks>
/// A name, not a capability: chosen once at a composition root, and nothing above it asks which one is running.
/// </remarks>
public enum InputTransport
{
    /// <summary>
    /// Window messages, with the target's own <c>GetCursorPos</c> and <c>GetKeyState</c> patched so it reads the
    /// position and key these messages mean. Needs no focus and leaves the user's mouse alone, but writes into the
    /// target.
    /// </summary>
    Patched,

    /// <summary>
    /// <c>SendInput</c>: the system is asked to produce the move and the click. Reaches only the foreground window and
    /// moves the user's cursor, and writes nothing into the target.
    /// </summary>
    Injected,

    /// <summary>
    /// Window messages alone, which need no focus. A program that reads the cursor itself, rather than the position in
    /// the message, acts wherever the user's cursor is.
    /// </summary>
    Posted,
}
