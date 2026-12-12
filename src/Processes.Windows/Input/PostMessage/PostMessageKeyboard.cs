using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>
/// Presses keys by posting <c>WM_KEYDOWN</c>/<c>WM_KEYUP</c> to the target's window, and <b>holds</b> them by injecting.
/// </summary>
/// <remarks>
/// A press is posted, as an event to the named window. A hold is state the target polls while handling a click, which a
/// posted <c>WM_KEYDOWN</c> does not set, so <see cref="KeyDown"/> and <see cref="KeyUp"/> inject and therefore also
/// reach the focused window.
/// </remarks>
internal sealed class PostMessageKeyboard : IKeyboard
{
    private readonly nint _window;
    private readonly IPostMessageApi _api;
    private readonly TimeProvider _timeProvider;

    /// <summary>The real-input keyboard a hold goes through, because a hold is state and not a message.</summary>
    private readonly IKeyboard _holds;

    /// <param name="api">The posted-message surface.</param>
    /// <param name="timeProvider">How long a press is held down.</param>
    /// <exception cref="ArgumentOutOfRangeException">The window is zero.</exception>
    /// <param name="args">The window posted key messages go to, and the keyboard a hold goes through.</param>
    public PostMessageKeyboard(PostMessageKeyboardArgs args, IPostMessageApi api, TimeProvider timeProvider)
    {
        var (window, holds) = args;


        if (window == 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(args),
                "A posted message needs a window; this handle is zero.");
        }

        _window = window;
        _api = api;
        _timeProvider = timeProvider;
        _holds = holds;
    }

    /// <inheritdoc />
    public bool CanPress => true;

    public ValueTask KeyDown(InputKey key) => _holds.KeyDown(key);

    /// <inheritdoc />
    /// <remarks>Injected for <see cref="KeyDown"/>'s reason: releasing a hold is the other half of the same state.</remarks>
    public ValueTask KeyUp(InputKey key) => _holds.KeyUp(key);

    /// <inheritdoc />
    /// <remarks>
    /// Posted, and it posts its own pair rather than going through <see cref="KeyDown"/>/<see cref="KeyUp"/>:
    /// routing a press through the injecting pair would send it to whatever window has focus instead of to
    /// the window the caller named.
    /// </remarks>
    public async ValueTask Press(InputKey key, TimeSpan? hold = null)
    {
        // SendInputKeyboard's guard: a posted down and up inside one poll of the target is a pair it
        // may see as neither, and posting does not change that.
        if (hold is { } requested)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(requested, TimeSpan.Zero, nameof(hold));
        }

        await Post(key, keyUp: false);

        await Task.Delay(hold ?? InputConstants.DefaultHold, _timeProvider);

        await Post(key, keyUp: true);
    }

    private ValueTask Post(InputKey key, bool keyUp)
    {
        // Decoded before anything is posted, so an unknown key is one failure with the key's name in
        // it rather than a message that reaches the target as some other key.
        var virtualKey = WindowsInputKeyMap.Decode(key);
        var scanCode = _api.ScanCode(virtualKey);

        _api.Post(
            _window,
            keyUp ? PostMessageConstants.KeyUp : PostMessageConstants.KeyDown,
            virtualKey,
            PostMessageParameters.Key(scanCode, keyUp),
            keyUp ? $"key {key} up" : $"key {key} down");

        return ValueTask.CompletedTask;
    }
}
