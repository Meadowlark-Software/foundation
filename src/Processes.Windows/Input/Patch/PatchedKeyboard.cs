using Meadowlark.Foundation.Processes.Input;
namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Posts key presses and patches the target's <c>GetKeyState</c> to report the key as down while it is held.</summary>
/// <remarks>
/// <see cref="Press"/> patches the key state around the posted messages; <see cref="KeyDown"/> and <see cref="KeyUp"/>
/// change only the key state.
/// </remarks>
internal sealed class PatchedKeyboard : IKeyboard
{
    private readonly IKeyboard _presses;
    private readonly IPatchedKeyState _state;

    /// <summary>Initializes a new instance of the <see cref="PatchedKeyboard"/> class.</summary>
    /// <param name="presses">The posted keyboard that sends the key messages.</param>
    /// <param name="state">The patch that reports the held key's state.</param>
    public PatchedKeyboard(IKeyboard presses, IPatchedKeyState state)
    {
        _presses = presses;
        _state = state;
    }

    /// <inheritdoc />
    public bool CanPress => true;

    /// <inheritdoc />
    public ValueTask KeyDown(InputKey key)
    {
        _state.Hold(WindowsInputKeyMap.Decode(key));

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask KeyUp(InputKey key)
    {
        _state.Release(WindowsInputKeyMap.Decode(key));

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    /// <remarks>
    /// The key state is patched before the key-down message and restored after the key-up message, even if posting
    /// throws.
    /// </remarks>
    public async ValueTask Press(InputKey key, TimeSpan? hold = null)
    {
        var virtualKey = WindowsInputKeyMap.Decode(key);

        _state.Hold(virtualKey);

        try
        {
            await _presses.Press(key, hold).ConfigureAwait(false);
        }
        finally
        {
            _state.Release(virtualKey);
        }
    }
}
