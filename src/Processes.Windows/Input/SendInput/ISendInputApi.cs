namespace Meadowlark.Foundation.Processes.Windows.Input.SendInput;

/// <summary>
/// Defines the Windows calls that inject input, from which the injected <see cref="Processes.Input.IPointer"/> and
/// <see cref="Processes.Input.IKeyboard"/> are built.
/// </summary>
/// <remarks>
/// Each call throws <see cref="System.ComponentModel.Win32Exception"/> if Windows does not accept the input, usually
/// because the target runs at a higher integrity level than this process.
/// </remarks>
public interface ISendInputApi
{
    /// <summary>Gets the position of the desktop cursor, in virtual-screen pixels.</summary>
    /// <exception cref="System.ComponentModel.Win32Exception">Windows cannot report the cursor position.</exception>
    DiscretePoint CursorPosition { get; }

    /// <summary>Moves the cursor by injecting an absolute move.</summary>
    /// <param name="screen">The position to move to, in virtual-screen pixels.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="InvalidOperationException">The virtual desktop reports no size.</exception>
    /// <remarks>
    /// Unlike <c>SetCursorPos</c>, an injected move is seen by a program that reads raw input. The position is rounded
    /// to about a pixel, so read it back rather than assume it.
    /// </remarks>
    ValueTask MoveTo(DiscretePoint screen);

    /// <summary>Injects a mouse event.</summary>
    /// <param name="flag">The <c>MOUSEEVENTF_*</c> value of the event.</param>
    /// <param name="what">A description of the event, for the exception message if Windows refuses it.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    ValueTask Inject(uint flag, string what);

    /// <summary>Injects a keyboard event.</summary>
    /// <param name="virtualKey">The virtual-key code.</param>
    /// <param name="keyUp"><see langword="true"/> to release the key; <see langword="false"/> to press it.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    ValueTask InjectKey(int virtualKey, bool keyUp);

    /// <summary>Presses a key, holds it, and releases it.</summary>
    /// <param name="virtualKey">The virtual-key code.</param>
    /// <param name="hold">How long to hold the key down.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="virtualKey"/> is zero or negative.</exception>
    ValueTask TapKey(int virtualKey, TimeSpan hold);
}
