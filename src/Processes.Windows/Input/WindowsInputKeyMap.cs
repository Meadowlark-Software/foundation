using System.Collections.Immutable;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input;

/// <summary>Provides the mapping from an <see cref="InputKey"/> to its Windows virtual-key code.</summary>
public static class WindowsInputKeyMap
{
    private static readonly ImmutableDictionary<InputKey, int> Codes = new Dictionary<InputKey, int>
    {
        [InputKey.Tab] = 0x09,
        [InputKey.Alt] = 0x12,

        // VK_CONTROL rather than VK_LCONTROL: the generic code
        // puts the machine into the "ctrl is down" state a program reads.
        [InputKey.Ctrl] = 0x11,
        [InputKey.Shift] = 0x10,
        [InputKey.Escape] = 0x1B,
        [InputKey.I] = 0x49,

        // VK_HOME, VK_DOWN and VK_RETURN; VK_DOWN rather than the numpad's VK_NUMPAD2 (0x62).
        [InputKey.Home] = 0x24,
        [InputKey.Down] = 0x28,
        [InputKey.Enter] = 0x0D,

        // VK_1..VK_4, the ASCII digits on the top row rather than the numpad's (VK_NUMPAD1 is 0x61).
        [InputKey.Digit1] = 0x31,
        [InputKey.Digit2] = 0x32,
        [InputKey.Digit3] = 0x33,
        [InputKey.Digit4] = 0x34,

        // VK_F1..VK_F8.
        [InputKey.F1] = 0x70,
        [InputKey.F2] = 0x71,
        [InputKey.F3] = 0x72,
        [InputKey.F4] = 0x73,
        [InputKey.F5] = 0x74,
        [InputKey.F6] = 0x75,
        [InputKey.F7] = 0x76,
        [InputKey.F8] = 0x77,

        // The letters are their ASCII codes.
        [InputKey.Q] = 0x51,
        [InputKey.C] = 0x43,
        [InputKey.T] = 0x54,
        [InputKey.O] = 0x4F,
        [InputKey.R] = 0x52,
    }.ToImmutableDictionary();

    /// <summary>Gets the Windows virtual-key code for a key.</summary>
    /// <param name="key">The key to decode.</param>
    /// <returns>The virtual-key code that presses <paramref name="key"/>.</returns>
    /// <exception cref="ArgumentException"><paramref name="key"/> has no virtual-key code in the map.</exception>
    public static int Decode(InputKey key)
    {
        if (Codes.TryGetValue(key, out var code))
        {
            return code;
        }

        throw new ArgumentException($"Unknown key: {key}", nameof(key));
    }
}
