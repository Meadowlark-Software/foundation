namespace Meadowlark.Foundation.Processes.Input;

/// <summary>
/// Where a synthetic click goes: the one seam between "issue a move" and the OS.
/// </summary>
/// <remarks>Screen coordinates; the caller converts from client space once.</remarks>
public interface IPointer
{
    /// <summary>Where the cursor is now, in virtual-screen pixels.</summary>
    ValueTask<DiscretePoint> GetPosition();

    /// <summary>Moves the cursor, in virtual-screen pixels.</summary>
    ValueTask MoveTo(DiscretePoint screen);

    /// <summary>
    /// Clicks once: down, a hold long enough for the target's input loop to see it, then up.
    /// </summary>
    /// <param name="modifiers">Which modifier keys the click carries, or <see cref="PointerModifiers.None"/>.</param>
    /// <remarks>
    /// <para>
    /// The hold is not zero: a program that polls its input may lose a down/up pair that falls between two polls.
    /// </para>
    /// <para>
    /// The injected transport reads real key state, a posted click reads only these flags; a caller wanting the same
    /// meaning on both does both. A transport that cannot honor a flag throws rather than dropping it.
    /// </para>
    /// </remarks>
    ValueTask Click(PointerModifiers modifiers = PointerModifiers.None);

    /// <summary>
    /// Clicks the right button once, holding it as <see cref="Click"/> does.
    /// </summary>
    ValueTask RightClick();
}
