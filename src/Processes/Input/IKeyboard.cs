namespace Meadowlark.Foundation.Processes.Input;

/// <summary>Provides methods that press and release keys.</summary>
/// <remarks>Hold a modifier key around a click with <see cref="KeyDown"/> and <see cref="KeyUp"/>.</remarks>
public interface IKeyboard
{
    /// <summary>Gets a value indicating whether the keyboard can press keys.</summary>
    /// <remarks>The value is <see langword="false"/> for a placeholder used where no keyboard is available.</remarks>
    bool CanPress { get; }

    /// <summary>Presses a key and leaves it down.</summary>
    /// <param name="key">The key to press.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    ValueTask KeyDown(InputKey key);

    /// <summary>Releases a key pressed with <see cref="KeyDown"/>.</summary>
    /// <param name="key">The key to release.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    ValueTask KeyUp(InputKey key);

    /// <summary>Presses and releases a key.</summary>
    /// <param name="key">The key to press.</param>
    /// <param name="hold">The time to hold the key, or <see langword="null"/> for <see cref="InputConstants.DefaultHold"/>.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    ValueTask Press(InputKey key, TimeSpan? hold = null);
}
