namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>Provides methods that build the <c>lParam</c> of posted mouse and key messages.</summary>
internal static class PostMessageParameters
{
    /// <summary>Builds the <c>lParam</c> of a mouse message, <c>MAKELPARAM(x, y)</c>, in client pixels.</summary>
    /// <remarks>
    /// Each coordinate is masked to 16 bits, as Windows does; a <c>y</c> above 32767 makes a valid negative <c>lParam</c>.
    /// </remarks>
    public static nint Point(DiscretePoint client) =>
        unchecked(((client.Y & 0xFFFF) << 16) | (client.X & 0xFFFF));

    /// <summary>
    /// Builds the <c>lParam</c> of a key message: a repeat count of 1, the scan code, and the previous-state and transition
    /// bits.
    /// </summary>
    /// <remarks>
    /// Bits 0-15 are the repeat count, 16-23 the scan code, 24 the extended-key flag, 29 the context code, 30 the previous
    /// state, and 31 the transition. The extended-key flag is clear because no <see cref="Processes.Input.InputKey"/> is an
    /// extended key.
    /// </remarks>
    public static nint Key(ushort scanCode, bool keyUp) =>
        unchecked(1 | (scanCode << 16) | (keyUp ? 1 << 30 : 0) | (keyUp ? 1 << 31 : 0));
}
