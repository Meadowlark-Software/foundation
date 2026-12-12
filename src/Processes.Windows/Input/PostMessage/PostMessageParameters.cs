namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>
/// The two <c>lParam</c> packings a posted input message is built from: a packed client point, and a
/// key's repeat and transition data.
/// </summary>
/// <remarks>Pure, so the bit layout is asserted by a test that needs no window.</remarks>
internal static class PostMessageParameters
{
    /// <summary>The <c>lParam</c> of a mouse message: <c>MAKELPARAM(x, y)</c>, in client pixels.</summary>
    /// <remarks>
    /// Masked rather than validated, as Windows truncates; <c>unchecked</c> because a <c>y</c> above 32767 makes a legitimate
    /// negative <c>lParam</c>.
    /// </remarks>
    public static nint Point(DiscretePoint client) =>
        unchecked((nint)(((client.Y & 0xFFFF) << 16) | (client.X & 0xFFFF)));

    /// <summary>
    /// The <c>lParam</c> of a key message: repeat count 1, the scan code, and the transition and
    /// previous-state bits.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Bits 0-15 repeat count, 16-23 scan code, 24 extended-key flag, 29 context code, 30 previous state, 31 transition. A
    /// posted message bypasses the input queue, so nothing fills these in.
    /// </para>
    /// <para>
    /// The extended-key flag is clear because no <see cref="Processes.Input.InputKey"/> is extended; one that is would take it from
    /// <c>MAPVK_VK_TO_VSC_EX</c> as a new parameter.
    /// </para>
    /// </remarks>
    public static nint Key(ushort scanCode, bool keyUp) =>
        unchecked((nint)(1 | (scanCode << 16) | (keyUp ? 1 << 30 : 0) | (keyUp ? 1 << 31 : 0)));
}
