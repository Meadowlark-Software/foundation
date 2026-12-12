namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>
/// The patched cursor read a pointer aims through: where the target believes the mouse is, and how it is told.
/// </summary>
/// <remarks>
/// A posted button message reuses its transport's last point, so <see cref="PatchedPointer.MoveTo"/> must write the stub
/// <i>and</i> keep that point in step. This seam reaches the property without opening a target for write.
/// </remarks>
internal interface IPatchedCursor
{
    /// <summary>Where the target currently believes the cursor is.</summary>
    /// <remarks>
    /// The aim rather than the desktop's cursor: a caller reading this back is checking what the target was told.
    /// </remarks>
    DiscretePoint Aim { get; }

    /// <summary>Re-aims the patched cursor read, which is how a click is pointed somewhere.</summary>
    /// <param name="screen">The point the target should believe the cursor is at, in virtual-screen pixels.</param>
    /// <remarks>Nothing on the desktop moves: the stub carries the point inside the target's own instruction stream.</remarks>
    void AimCursorAt(DiscretePoint screen);
}
