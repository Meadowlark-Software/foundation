using System.Diagnostics.CodeAnalysis;

namespace Meadowlark.Foundation.Processes.Input;

/// <summary>
/// The one input surface a gesture goes through: the pointer and the keyboard as one capability.
/// </summary>
/// <remarks>
/// <para>
/// Adds the one gesture neither <see cref="IPointer"/> nor <see cref="IKeyboard"/> can express alone: a click carrying
/// a modifier, which needs both key state and the flag.
/// </para>
/// <para>
/// No time and no geometry: the settle is the caller's, and client-to-screen conversion belongs with the window.
/// </para>
/// </remarks>
public interface IInputSurface
{
    /// <summary>
    /// Whether this surface can press a key, which is what a chorded click needs.
    /// </summary>
    /// <remarks>
    /// A keyboard that cannot press answers <c>false</c> and throws from every press, since a silent no-op keyboard would
    /// report gestures that never happened.
    /// </remarks>
    bool HoldsKeys { get; }

    /// <summary>Moves the cursor, in virtual-screen pixels.</summary>
    /// <param name="screen">Where to put the cursor.</param>
    ValueTask MoveTo(DiscretePoint screen);

    /// <summary>Presses and releases a key, holding it for <see cref="InputConstants.DefaultHold"/> unless told otherwise.</summary>
    /// <param name="key">Which key.</param>
    /// <param name="hold">How long to hold it, or <c>null</c> for the mechanism's default.</param>
    /// <exception cref="InvalidOperationException">This surface holds no keyboard.</exception>
    [SuppressMessage(
        "ApiDesign",
        "RS0027:API with optional parameter(s) should have the most parameters amongst its public overloads",
        Justification = "The overloads differ in their second parameter's type, so a call never changes which it means.")]
    ValueTask Press(InputKey key, TimeSpan? hold = null);

    /// <summary>Presses and releases a key with modifier keys held around it.</summary>
    /// <param name="key">Which key.</param>
    /// <param name="modifiers">Which modifier keys are held through the press.</param>
    /// <exception cref="InvalidOperationException">This surface holds no keyboard.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A flag has no key to hold.</exception>
    ValueTask Press(InputKey key, PointerModifiers modifiers);

    /// <summary>Clicks the left button where the cursor already is, holding any modifier the gesture carries.</summary>
    /// <param name="modifiers">Which modifier keys the click carries, or <see cref="PointerModifiers.None"/>.</param>
    /// <exception cref="InvalidOperationException">The click carries a modifier and this surface holds no keyboard.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A flag has no key to hold, so the gesture cannot be made whole.</exception>
    /// <remarks>Moves nothing; aim first with <see cref="MoveTo"/>.</remarks>
    ValueTask Click(PointerModifiers modifiers = PointerModifiers.None);

    /// <summary>Clicks the right button where the cursor is.</summary>
    ValueTask RightClick();
}
