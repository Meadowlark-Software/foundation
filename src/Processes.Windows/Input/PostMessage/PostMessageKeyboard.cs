using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>Presses keys by posting <c>WM_KEYDOWN</c> and <c>WM_KEYUP</c> to a window, and holds them by injecting input.</summary>
/// <remarks>
/// A posted <c>WM_KEYDOWN</c> does not set the key state a program polls, so <see cref="KeyDown"/> and <see cref="KeyUp"/>
/// inject input, which goes to the focused window.
/// </remarks>
internal sealed class PostMessageKeyboard : IKeyboard
{
    private readonly nint _window;
    private readonly IPostMessageApi _api;
    private readonly TimeProvider _timeProvider;

    /// <summary>The injected keyboard that holds a key.</summary>
    private readonly IKeyboard _holds;

    /// <summary>Initializes a new instance of the <see cref="PostMessageKeyboard"/> class.</summary>
    /// <param name="args">The window to post key messages to, and the keyboard that holds a key.</param>
    /// <param name="api">The API that posts the messages.</param>
    /// <param name="timeProvider">The time provider that times how long a key press is held.</param>
    /// <exception cref="ArgumentOutOfRangeException">The window handle is zero.</exception>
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

    /// <inheritdoc />
    public ValueTask KeyDown(InputKey key) => _holds.KeyDown(key);

    /// <inheritdoc />
    /// <remarks>Injected, like <see cref="KeyDown"/>.</remarks>
    public ValueTask KeyUp(InputKey key) => _holds.KeyUp(key);

    /// <inheritdoc />
    /// <remarks>
    /// The key messages are posted to the window, not injected through <see cref="KeyDown"/> and <see cref="KeyUp"/>, which
    /// would reach the focused window instead.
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
