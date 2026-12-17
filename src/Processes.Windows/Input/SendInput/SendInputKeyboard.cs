using Meadowlark.Foundation.Processes.Input;
namespace Meadowlark.Foundation.Processes.Windows.Input.SendInput;

/// <summary>Provides a keyboard that presses keys by injecting keyboard events through <see cref="ISendInputApi"/>.</summary>
/// <remarks>Injected input goes to the focused window.</remarks>
public sealed class SendInputKeyboard : IKeyboard
{
    private readonly ISendInputApi _sendInput;

    /// <summary>Initializes a new instance of the <see cref="SendInputKeyboard"/> class.</summary>
    /// <param name="sendInput">The API that injects the key events.</param>
    public SendInputKeyboard(ISendInputApi sendInput) => _sendInput = sendInput;

    /// <inheritdoc />
    public bool CanPress => true;

    /// <inheritdoc/>
    public ValueTask KeyDown(InputKey key)
    {
        return _sendInput.InjectKey(WindowsInputKeyMap.Decode(key), false);
    }

    /// <inheritdoc/>
    public ValueTask KeyUp(InputKey key)
    {
        return _sendInput.InjectKey(WindowsInputKeyMap.Decode(key), true);
    }

    /// <inheritdoc/>
    public ValueTask Press(InputKey key, TimeSpan? hold = null)
    {
        // SendInputPointer's guard, for the same reason: a hold of zero or less puts the key's
        // down and up events inside one poll of the target, which it may see as neither.
        if (hold is { } requested)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(requested, TimeSpan.Zero, nameof(hold));
        }

        return _sendInput.TapKey(WindowsInputKeyMap.Decode(key), hold ?? InputConstants.DefaultHold);
    }
}
