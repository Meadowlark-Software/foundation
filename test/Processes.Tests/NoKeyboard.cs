using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>Represents a keyboard that cannot press keys and throws from every key method.</summary>
/// <remarks>It throws because doing nothing would report a press that never happened.</remarks>
internal sealed class NoKeyboard : IKeyboard
{
    /// <summary>Gets the only instance.</summary>
    public static NoKeyboard Instance { get; } = new();

    private NoKeyboard()
    {
    }

    /// <inheritdoc />
    public bool CanPress => false;

    /// <inheritdoc />
    public ValueTask KeyDown(InputKey key) => throw Refuse(key, "hold");

    /// <inheritdoc />
    public ValueTask KeyUp(InputKey key) => throw Refuse(key, "release");

    /// <inheritdoc />
    public ValueTask Press(InputKey key, TimeSpan? hold = null) => throw Refuse(key, "press");

    /// <summary>Creates the exception that names the key and the action.</summary>
    private static InvalidOperationException Refuse(InputKey key, string action) =>
        new(
            $"This session has no keyboard, so it cannot {action} '{key}'. Check IInputSurface.HoldsKeys first.");
}
