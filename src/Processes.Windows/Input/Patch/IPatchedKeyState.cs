namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Defines methods that make a target's <c>GetKeyState</c> report a key as held, which a posted message cannot.</summary>
internal interface IPatchedKeyState
{
    /// <summary>Makes the target's <c>GetKeyState</c> report a key as down.</summary>
    /// <param name="virtualKey">The virtual-key code, as <see cref="WindowsInputKeyMap"/> decodes an <see cref="Processes.Input.InputKey"/>.</param>
    void Hold(int virtualKey);

    /// <summary>Stops reporting a key as held, and restores the original <c>GetKeyState</c> when no key is held.</summary>
    /// <param name="virtualKey">The virtual-key code to release.</param>
    /// <remarks>Several keys can be held at once, so releasing a key leaves a modifier held around it down.</remarks>
    void Release(int virtualKey);
}
