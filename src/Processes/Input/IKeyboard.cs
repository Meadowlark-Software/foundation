namespace Meadowlark.Foundation.Processes.Input;

/// <summary>
/// Presses and releases keys, without naming the mechanism that does it.
/// </summary>
/// <remarks>
/// Hold a modifier around a click with <see cref="KeyDown"/> and <see cref="KeyUp"/>; <see cref="Press"/> holds for
/// <see cref="InputConstants.DefaultHold"/> by default.
/// </remarks>
public interface IKeyboard
{
    /// <summary>
    /// Whether this keyboard can press at all.
    /// </summary>
    /// <remarks>A session without a keyboard holds a substitute rather than a null, so this must be answerable.</remarks>
    bool CanPress { get; }

    /// <summary>Presses a key down and leaves it down.</summary>
    ValueTask KeyDown(InputKey key);

    /// <summary>Releases a key, ending a hold begun with <see cref="KeyDown"/>.</summary>
    ValueTask KeyUp(InputKey key);

    /// <summary>
    /// Presses and releases a key, holding it for <paramref name="hold"/> or for
    /// <see cref="InputConstants.DefaultHold"/> when none is given.
    /// </summary>
    ValueTask Press(InputKey key, TimeSpan? hold = null);
}
