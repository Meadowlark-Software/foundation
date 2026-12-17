namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Defines methods that make a target's <c>GetKeyState</c> report a key as held, which a posted message cannot.</summary>
internal interface IPatchedKeyState
{
    /// <summary>Makes the target's <c>GetKeyState</c> report a key as down.</summary>
    /// <param name="virtualKey">The virtual-key code, as <see cref="WindowsInputKeyMap"/> decodes an <see cref="Processes.Input.InputKey"/>.</param>
    void Hold(int virtualKey);

    /// <summary>Stops reporting a key as held, and restores the original <c>GetKeyState</c> when no key is held.</summary>
    /// <remarks>Keys are held together, so a modifier held around a pressed key stays down after the key is released.</remarks>
    /// <param name="virtualKey">The virtual-key code to release.</param>
    void Release(int virtualKey);
}
