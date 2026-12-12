using Meadowlark.Foundation.Processes.Windows.Input.PostMessage;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>
/// The pointer half of a patched session: buttons posted to the window, position served by the patched read.
/// </summary>
/// <remarks>
/// A move writes the stub and then moves the button transport to the same point, because a posted button reuses its
/// transport's last point. Hold, messages and failure wording stay the posted pointer's.
/// </remarks>
internal sealed class PatchedPointer : IPointer
{
    private readonly IPointer _buttons;
    private readonly IPatchedCursor _cursor;
    private readonly PostMessageHover? _hover;

    /// <param name="buttons">The transport that delivers the button, unchanged.</param>
    /// <param name="cursor">The patched read this pointer aims through.</param>
    /// <param name="hover">
    /// Whether to tell the window it is under the mouse before each move, with the hit-test/set-cursor pair.
    /// <c>null</c> is the stub-and-move pair alone, for a diagnostic that attributes a reading to one
    /// mechanism.
    /// </param>
    public PatchedPointer(IPointer buttons, IPatchedCursor cursor, PostMessageHover? hover = null)
    {
        _buttons = buttons;
        _cursor = cursor;
        _hover = hover;
    }

    /// <summary>
    /// Where the target believes the cursor is, which is the aim rather than the user's mouse.
    /// </summary>
    /// <remarks>The aim, not the OS cursor, so the reading agrees with every click this pointer sends.</remarks>
    public ValueTask<DiscretePoint> GetPosition() => ValueTask.FromResult(_cursor.Aim);

    /// <summary>
    /// Re-aims the patched cursor read and moves the button transport to the same point. Nothing on the desktop
    /// moves.
    /// </summary>
    /// <param name="screen">The point the target should believe the cursor is at, in virtual-screen pixels.</param>
    /// <remarks>
    /// Aim the stub, hover, then move the button transport, so the following button message carries the aim.
    /// </remarks>
    public ValueTask MoveTo(DiscretePoint screen)
    {
        _cursor.AimCursorAt(screen);
        _hover?.Hover(screen);

        return _buttons.MoveTo(screen);
    }

    /// <inheritdoc />
    /// <remarks>
    /// The click and its modifiers both go to the composed pointer, which is the posting one: the patch supplies
    /// the <i>position</i> while the click itself is a posted message, so a modifier has to travel the posting
    /// transport's way — in the button messages' <c>wParam</c>.
    /// </remarks>
    public ValueTask Click(PointerModifiers modifiers = PointerModifiers.None) => _buttons.Click(modifiers);

    /// <inheritdoc />
    public ValueTask RightClick() => _buttons.RightClick();
}
