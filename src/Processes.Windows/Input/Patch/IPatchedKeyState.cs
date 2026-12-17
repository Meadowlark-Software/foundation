namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Defines methods that make a target's <c>GetKeyState</c> report a key as held, which a posted message cannot.</summary>
internal interface IPatchedKeyState
{
    /// <summary>Makes the target's <c>GetKeyState</c> report a key as down.</summary>
    /// <param name="virtualKey">The virtual-key code, as <see cref="WindowsInputKeyMap"/> decodes an <see cref="Processes.Input.InputKey"/>.</param>
    void Hold(int virtualKey);

    /// <summary>Restores the original <c>GetKeyState</c> if a key is the one held.</summary>
    /// <param name="virtualKey">The virtual-key code to release.</param>
    void Release(int virtualKey);
}
