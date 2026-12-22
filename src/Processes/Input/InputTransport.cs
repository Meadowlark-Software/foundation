namespace Meadowlark.Foundation.Processes.Input;

/// <summary>Specifies the mechanism that sends pointer and keyboard input to a process.</summary>
/// <remarks>Choose one when composing the application; code that sends input does not depend on it.</remarks>
public enum InputTransport
{
    /// <summary>
    /// Window messages, with the process's <c>GetCursorPos</c> and <c>GetKeyState</c> patched to return the position and
    /// keys the messages describe. It needs no focus and does not move the user's cursor, but writes into the process.
    /// </summary>
    Patched,

    /// <summary>
    /// <c>SendInput</c>, which has the operating system produce the input. It reaches only the foreground window and
    /// moves the user's cursor, but writes nothing into the process.
    /// </summary>
    Injected,

    /// <summary>
    /// Window messages alone, which need no focus. A program that reads the cursor position itself, instead of from the
    /// message, acts wherever the user's cursor is.
    /// </summary>
    Posted,
}
