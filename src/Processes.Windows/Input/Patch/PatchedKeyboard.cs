using Meadowlark.Foundation.Processes.Input;
namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>
/// The patched transport's keyboard: presses are posted, and the key's state is held through the session's
/// <c>GetKeyState</c> stub for as long as the press or hold lasts.
/// </summary>
/// <remarks>
/// A posted <c>WM_KEYDOWN</c> updates no key state, so a program polling <c>GetKeyState</c> needs the session's stub.
/// <see cref="Press"/> holds the state around the posted pair;
/// <see cref="KeyDown"/> and <see cref="KeyUp"/> are state alone.
/// </remarks>
internal sealed class PatchedKeyboard : IKeyboard
{
    private readonly IKeyboard _presses;
    private readonly IPatchedKeyState _state;

    /// <param name="presses">The posted keyboard that delivers the down/up events.</param>
    /// <param name="state">The session that supplies the held key's state.</param>
    public PatchedKeyboard(IKeyboard presses, IPatchedKeyState state)
    {
        _presses = presses;
        _state = state;
    }

    /// <inheritdoc />
    /// <inheritdoc />
    public bool CanPress => true;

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
    /// The state is held before the posted down and released after the posted up, so a program that polls while it
    /// handles either message sees the key down. The release runs even when the post throws, because a state left
    /// patched is the target believing a key is held after the press failed.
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
