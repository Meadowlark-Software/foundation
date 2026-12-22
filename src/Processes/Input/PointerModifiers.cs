namespace Meadowlark.Foundation.Processes.Input;

/// <summary>Specifies the modifier keys a click carries.</summary>
/// <remarks>There is no <c>Alt</c>, because a posted mouse message cannot carry it.</remarks>
[Flags]
public enum PointerModifiers
{
    /// <summary>No modifier keys.</summary>
    None = 0,

    /// <summary>The Ctrl key.</summary>
    Ctrl = 1,

    /// <summary>The Shift key.</summary>
    Shift = 2,
}
