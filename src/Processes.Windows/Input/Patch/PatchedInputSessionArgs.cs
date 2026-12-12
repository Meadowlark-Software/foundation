using Meadowlark.Foundation.Processes.Input;
using Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>A <see cref="PatchedInputSession"/>'s runtime input: the applied patches and the transports they aim.</summary>
internal sealed record PatchedInputSessionArgs(
    SessionPatches Patches,
    KeyStatePatch KeyState,
    IPointer Buttons,
    IKeyboard Keys,
    DiscretePoint Aim,
    PostMessageHover? Hover)
{
    /// <summary>The exports a killed session had left stubbed, restored before this session patched them.</summary>
    public IReadOnlyList<string> Repaired { get; init; } = [];
}
