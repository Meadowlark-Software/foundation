using Meadowlark.Foundation.Processes.Windows.Input.PostMessage;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Posts mouse buttons to a window and reports the position through the patched <c>GetCursorPos</c>.</summary>
/// <remarks>
/// A move rewrites the stub and then moves the posted pointer to the same point, because a posted button message uses the
/// posted pointer's last point.
/// </remarks>
internal sealed class PatchedPointer : IPointer
{
    private readonly IPointer _buttons;
    private readonly IPatchedCursor _cursor;
    private readonly PostMessageHover? _hover;

    /// <summary>Initializes a new instance of the <see cref="PatchedPointer"/> class.</summary>
    /// <param name="buttons">The posted pointer that sends button messages.</param>
    /// <param name="cursor">The patched cursor this pointer aims.</param>
    /// <param name="hover">The hover messages to send before each move, or <see langword="null"/> to send none.</param>
    public PatchedPointer(IPointer buttons, IPatchedCursor cursor, PostMessageHover? hover = null)
    {
        _buttons = buttons;
        _cursor = cursor;
        _hover = hover;
    }

    /// <summary>Gets the cursor position the target reads, not the position of the user's mouse.</summary>
    public ValueTask<DiscretePoint> GetPosition() => ValueTask.FromResult(_cursor.Aim);

    /// <summary>Sets the cursor position the target reads and moves the posted pointer to it; the desktop cursor does not move.</summary>
    /// <param name="screen">The position, in virtual-screen pixels.</param>
    public ValueTask MoveTo(DiscretePoint screen)
    {
        _cursor.AimCursorAt(screen);
        _hover?.Hover(screen);

        return _buttons.MoveTo(screen);
    }

    /// <inheritdoc />
    /// <remarks>The click is posted, and its modifiers travel in the button messages' <c>wParam</c>.</remarks>
    public ValueTask Click(PointerModifiers modifiers = PointerModifiers.None) => _buttons.Click(modifiers);

    /// <inheritdoc />
    public ValueTask RightClick() => _buttons.RightClick();
}
