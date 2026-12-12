namespace Meadowlark.Foundation.Processes.Windows.Input.SendInput;

/// <summary>
/// The Windows input calls that <see cref="Processes.Input.IPointer"/> and <see cref="Processes.Input.IKeyboard"/> are built
/// from, behind an interface so that both can be constructed and substituted without a desktop.
/// </summary>
/// <remarks>
/// Carries Windows details that <see cref="Processes.Input.IPointer"/> and <see cref="Processes.Input.IKeyboard"/> keep off a consumer's surface; a second
/// transport implements those, not this.
/// </remarks>
public interface ISendInputApi
{
    /// <summary>The cursor's position, as the OS reports it.</summary>
    /// <remarks>
    /// Synchronous and cannot be made asynchronous — a getter cannot await — so a transport that
    /// had to ask a process or a socket for the position cannot be written against this shape.
    /// </remarks>
    DiscretePoint CursorPosition { get; }

    /// <summary>Moves the cursor by injecting an absolute move.</summary>
    /// <remarks>
    /// An injected move rather than <c>SetCursorPos</c>, because the latter generates no input
    /// event and a DirectInput-style program therefore never learns the cursor moved.
    /// </remarks>
    ValueTask MoveTo(DiscretePoint screen);

    /// <summary>Injects one mouse event carrying <paramref name="flag"/>.</summary>
    /// <param name="flag">A <c>MOUSEEVENTF_*</c> value naming the event.</param>
    /// <param name="what">How the event is described if the OS refuses it.</param>
    ValueTask Inject(uint flag, string what);

    /// <summary>Injects one keyboard event for a virtual-key code.</summary>
    ValueTask InjectKey(int virtualKey, bool keyUp);

    /// <summary>Presses and releases a virtual key, holding it for <paramref name="hold"/>.</summary>
    ValueTask TapKey(int virtualKey, TimeSpan hold);
}
