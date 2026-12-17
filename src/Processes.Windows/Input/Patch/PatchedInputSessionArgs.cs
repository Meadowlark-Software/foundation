using Meadowlark.Foundation.Processes.Input;
using Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Represents the arguments of a <see cref="PatchedInputSession"/>: the applied patches and the input they aim.</summary>
internal sealed record PatchedInputSessionArgs(
    SessionPatches Patches,
    KeyStatePatch KeyState,
    IPointer Buttons,
    IKeyboard Keys,
    DiscretePoint Aim,
    PostMessageHover? Hover)
{
    /// <summary>Gets the exports a terminated session left patched, which were restored before this session patched.</summary>
    public IReadOnlyList<string> Repaired { get; init; } = [];
}
