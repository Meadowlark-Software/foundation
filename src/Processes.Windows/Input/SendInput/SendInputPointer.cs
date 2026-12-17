using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.SendInput;

/// <summary>Clicks and moves the mouse by injecting input, as a real mouse does.</summary>
/// <remarks>
/// A program that reads raw input sees injected input, unlike a posted message or <c>SetCursorPos</c>. A move rounds to
/// about a pixel. This class is not thread-safe.
/// </remarks>
internal sealed class SendInputPointer : IPointer
{
    private readonly ISendInputApi _sendInput;
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _hold;

    public SendInputPointer(ISendInputApi sendInput, TimeProvider timeProvider, TimeSpan? hold = null)
    {
        // A non-positive hold lands down and up in one instant, which a program that polls may miss; refuse it rather than
        // substituting the default.
        if (hold is { } requested)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(requested, TimeSpan.Zero, nameof(hold));
        }

        _sendInput = sendInput;
        _timeProvider = timeProvider;
        _hold = hold ?? InputConstants.DefaultHold;
    }

    /// <inheritdoc/>
    public ValueTask<DiscretePoint> GetPosition() => ValueTask.FromResult(_sendInput.CursorPosition);

    private ValueTask LeftDown() => _sendInput.Inject(SendInputConstants.MouseEventLeftDown, "left button down");

    private ValueTask LeftUp() => _sendInput.Inject(SendInputConstants.MouseEventLeftUp, "left button up");

    /// <inheritdoc/>
    /// <remarks>
    /// <paramref name="modifiers"/> is ignored; hold a modifier with <c>IKeyboard.KeyDown</c> instead.
    /// </remarks>
    public async ValueTask Click(PointerModifiers modifiers = PointerModifiers.None)
    {
        _ = modifiers;

        await LeftDown();

        await Task.Delay(_hold, _timeProvider);

        await LeftUp();
    }

    private ValueTask RightDown() => _sendInput.Inject(SendInputConstants.MouseEventRightDown, "right button down");

    private ValueTask RightUp() => _sendInput.Inject(SendInputConstants.MouseEventRightUp, "right button up");

    /// <inheritdoc/>
    /// <remarks>The button is held as long as in <see cref="Click"/>.</remarks>
    public async ValueTask RightClick()
    {
        await RightDown();

        await Task.Delay(_hold, _timeProvider);

        await RightUp();
    }

    public ValueTask MoveTo(DiscretePoint screen) => _sendInput.MoveTo(screen);
}
