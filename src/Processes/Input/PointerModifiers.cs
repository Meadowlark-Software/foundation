namespace Meadowlark.Foundation.Processes.Input;

/// <summary>
/// The modifier keys a click can carry, by meaning rather than by code.
/// </summary>
/// <remarks>
/// The flags reach <see cref="IPointer"/> because a posted click carries no key state and learns the modifier from its
/// <c>wParam</c>. No <c>Alt</c>: the mouse-message word cannot carry it.
/// </remarks>
[Flags]
public enum PointerModifiers
{
    /// <summary>No modifier: a plain click.</summary>
    None = 0,

    /// <summary>The Ctrl key.</summary>
    Ctrl = 1,

    /// <summary>The Shift key.</summary>
    Shift = 2,
}
