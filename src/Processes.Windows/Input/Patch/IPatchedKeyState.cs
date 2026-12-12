namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>
/// Supplies a held key's state inside the target, because a posted key message does not.
/// </summary>
/// <remarks>
/// A hold is state the target polls, which a message cannot carry: the session stubs <c>GetKeyState</c> to report the key
/// down and restores it when the hold ends.
/// </remarks>
internal interface IPatchedKeyState
{
    /// <summary>Makes the target's <c>GetKeyState</c> report this virtual key as held.</summary>
    /// <param name="virtualKey">The virtual-key code, as <see cref="WindowsInputKeyMap"/> decodes an <see cref="Processes.Input.InputKey"/>.</param>
    void Hold(int virtualKey);

    /// <summary>Restores the image's own <c>GetKeyState</c> when this is the key currently held.</summary>
    /// <param name="virtualKey">The virtual-key code being released.</param>
    void Release(int virtualKey);
}
