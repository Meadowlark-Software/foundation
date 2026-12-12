namespace Meadowlark.Foundation.Processes.Windows.Input.SendInput;

/// <summary>
/// The Win32 values the input calls take, named rather than spelled at each call site.
/// </summary>
internal static class SendInputConstants
{
    public const uint InputMouse = 0;
    public const uint InputKeyboard = 1;
    public const uint MouseEventMove = 0x0001;
    public const uint MouseEventLeftDown = 0x0002;
    public const uint MouseEventLeftUp = 0x0004;

    /// <summary>The right button, pressed.</summary>
    public const uint MouseEventRightDown = 0x0008;

    /// <summary>The right button's release.</summary>
    public const uint MouseEventRightUp = 0x0010;

    public const uint MouseEventAbsolute = 0x8000;

    /// <summary>Maps absolute coordinates against the whole virtual desktop, not the primary monitor.</summary>
    public const uint MouseEventVirtualDesk = 0x4000;

    /// <summary>Keeps small movements from being merged with the previous event.</summary>
    /// <remarks>
    /// Without it Windows may coalesce a short move into the one before it, which for a click
    /// sequence as fast as this one means a program can see the previous position instead of this one.
    /// </remarks>
    public const uint MouseEventMoveNoCoalesce = 0x2000;

    public const int SmXVirtualScreen = 76;
    public const int SmYVirtualScreen = 77;
    public const int SmCxVirtualScreen = 78;
    public const int SmCyVirtualScreen = 79;
}
