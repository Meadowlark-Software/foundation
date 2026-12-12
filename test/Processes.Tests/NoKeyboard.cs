using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>
/// The keyboard a session without one holds, so no member is ever null — and so every press it receives fails loudly.
/// </summary>
/// <remarks>
/// Refuses rather than doing nothing: a silent press would report a gesture that never happened. A caller
/// wanting its own message asks <see cref="IInputSurface.HoldsKeys"/> first.
/// </remarks>
internal sealed class NoKeyboard : IKeyboard
{
    /// <summary>The one instance, because this keyboard holds no state.</summary>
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

    /// <summary>The refusal, naming the key and what was asked of it.</summary>
    private static InvalidOperationException Refuse(InputKey key, string action) =>
        new(
            $"This session holds no keyboard, so it cannot {action} '{key}': a substitute that silently did nothing " +
            "would report an action that never reached the target. Ask IInputSurface.HoldsKeys before the gesture and " +
            "refuse by name");
}
