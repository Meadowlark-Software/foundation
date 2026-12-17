using System.Diagnostics.CodeAnalysis;

namespace Meadowlark.Foundation.Processes.Input;

/// <summary>Provides a pointer and a keyboard as one input surface, including clicks and presses with modifier keys held.</summary>
/// <remarks>
/// It neither waits between gestures nor converts client-area points to screen points; the caller does both.
/// </remarks>
public interface IInputSurface
{
    /// <summary>Gets a value indicating whether the surface can press keys, which a click with modifiers needs.</summary>
    /// <remarks>If this is <see langword="false"/>, every press, and every click with modifiers, throws.</remarks>
    bool HoldsKeys { get; }

    /// <summary>Moves the cursor.</summary>
    /// <param name="screen">The position to move the cursor to, in virtual-screen pixels.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    ValueTask MoveTo(DiscretePoint screen);

    /// <summary>Presses and releases a key.</summary>
    /// <param name="key">The key to press.</param>
    /// <param name="hold">The time to hold the key, or <see langword="null"/> for <see cref="InputConstants.DefaultHold"/>.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="InvalidOperationException">The surface cannot press keys.</exception>
    [SuppressMessage(
        "ApiDesign",
        "RS0027:API with optional parameter(s) should have the most parameters amongst its public overloads",
        Justification = "The overloads differ in their second parameter's type, so a call never changes which it means.")]
    ValueTask Press(InputKey key, TimeSpan? hold = null);

    /// <summary>Presses and releases a key with modifier keys held.</summary>
    /// <param name="key">The key to press.</param>
    /// <param name="modifiers">The modifier keys to hold through the press.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="InvalidOperationException">The surface cannot press keys.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="modifiers"/> has a flag with no key.</exception>
    ValueTask Press(InputKey key, PointerModifiers modifiers);

    /// <summary>Clicks the left button at the cursor's position, holding any modifier keys.</summary>
    /// <param name="modifiers">The modifier keys to hold through the click, or <see cref="PointerModifiers.None"/>.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="modifiers"/> is not <see cref="PointerModifiers.None"/> and the surface cannot press keys.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="modifiers"/> has a flag with no key.</exception>
    /// <remarks>It does not move the cursor; call <see cref="MoveTo"/> first.</remarks>
    ValueTask Click(PointerModifiers modifiers = PointerModifiers.None);

    /// <summary>Clicks the right button at the cursor's position.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    ValueTask RightClick();
}
