using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.SendInput;

/// <summary>
/// Issues clicks through the ordinary Windows input stack.
/// </summary>
/// <remarks>
/// <para>
/// A program that reads raw input ignores a posted <c>WM_LBUTTONDOWN</c>, so this enters where a real mouse does.
/// </para>
/// <para>
/// Moves are injected, not <c>SetCursorPos</c>, which raw capture never sees. The absolute position rounds to the nearest
/// pixel; the round trip is read back rather than assumed. Not thread-safe.
/// </para>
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
    /// Flags are ignored: modifier state is the real one, set by the caller through <c>IKeyboard.KeyDown</c>. A flag without
    /// a held key is a mistake this transport cannot detect.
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
    /// <remarks>
    /// The same hold as the left click and for the same reason: a down/up pair inside one poll of the
    /// target may be missed.
    /// </remarks>
    public async ValueTask RightClick()
    {
        await RightDown();

        await Task.Delay(_hold, _timeProvider);

        await RightUp();
    }

    public ValueTask MoveTo(DiscretePoint screen) => _sendInput.MoveTo(screen);
}
