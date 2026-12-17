namespace Meadowlark.Foundation.Processes.Windows.Input.SendInput;

/// <summary>Provides the Win32 values that the input calls take.</summary>
internal static class SendInputConstants
{
    public const uint InputMouse = 0;
    public const uint InputKeyboard = 1;
    public const uint MouseEventMove = 0x0001;
    public const uint MouseEventLeftDown = 0x0002;
    public const uint MouseEventLeftUp = 0x0004;

    /// <summary><c>MOUSEEVENTF_RIGHTDOWN</c>: the right button was pressed.</summary>
    public const uint MouseEventRightDown = 0x0008;

    /// <summary><c>MOUSEEVENTF_RIGHTUP</c>: the right button was released.</summary>
    public const uint MouseEventRightUp = 0x0010;

    public const uint MouseEventAbsolute = 0x8000;

    /// <summary><c>MOUSEEVENTF_VIRTUALDESK</c>: maps absolute coordinates to the whole virtual desktop, not the primary monitor.</summary>
    public const uint MouseEventVirtualDesk = 0x4000;

    /// <summary><c>MOUSEEVENTF_MOVE_NOCOALESCE</c>: stops Windows from merging a move with the previous one.</summary>
    /// <remarks>Without it, a program may see the previous position when a click follows a move quickly.</remarks>
    public const uint MouseEventMoveNoCoalesce = 0x2000;

    public const int SmXVirtualScreen = 76;
    public const int SmYVirtualScreen = 77;
    public const int SmCxVirtualScreen = 78;
    public const int SmCyVirtualScreen = 79;
}
