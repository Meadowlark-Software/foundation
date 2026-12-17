namespace Meadowlark.Foundation.Processes.Input;

/// <summary>Provides methods that move the cursor and click.</summary>
/// <remarks>Points are in virtual-screen pixels; the caller converts from client-area points.</remarks>
public interface IPointer
{
    /// <summary>Gets the cursor's position.</summary>
    /// <returns>A task whose result is the cursor's position, in virtual-screen pixels.</returns>
    ValueTask<DiscretePoint> GetPosition();

    /// <summary>Moves the cursor.</summary>
    /// <param name="screen">The position to move the cursor to, in virtual-screen pixels.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    ValueTask MoveTo(DiscretePoint screen);

    /// <summary>Clicks the left button once, holding it long enough for a program that polls its input to see it.</summary>
    /// <param name="modifiers">The modifier flags the click carries, or <see cref="PointerModifiers.None"/>.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>
    /// A posted click reads only <paramref name="modifiers"/>, while the injected transport reads real key state; to mean
    /// the same on both, also hold the keys, as <see cref="IInputSurface.Click"/> does. A transport that cannot honor a
    /// flag throws instead of dropping it.
    /// </remarks>
    ValueTask Click(PointerModifiers modifiers = PointerModifiers.None);

    /// <summary>Clicks the right button once, holding it as <see cref="Click"/> does.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    ValueTask RightClick();
}
