namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Defines the patched cursor position a target reads.</summary>
internal interface IPatchedCursor
{
    /// <summary>Gets the cursor position the target reads, not the position of the desktop cursor.</summary>
    DiscretePoint Aim { get; }

    /// <summary>Sets the cursor position the target reads; the desktop cursor does not move.</summary>
    /// <param name="screen">The position, in virtual-screen pixels.</param>
    void AimCursorAt(DiscretePoint screen);
}
