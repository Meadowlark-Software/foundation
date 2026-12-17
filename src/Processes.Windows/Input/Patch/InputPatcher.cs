using Meadowlark.Foundation.Processes.Windows.Input.PostMessage;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Patches the cursor, key-state, and mouse-leave functions of <c>user32</c> in a target.</summary>
internal sealed class InputPatcher : IInputPatcher
{
    private readonly IRemotePatcher _patches;
    private readonly IPeImageSections _sections;
    private readonly IStaleStubRepair _repair;

    public InputPatcher(
        IRemotePatcher patches,
        IPeImageSections sections,
        IStaleStubRepair repair)
    {
        _patches = patches;
        _sections = sections;
        _repair = repair;
    }

    /// <inheritdoc />
    public PatchedInputSession Apply(
        RemoteProcess target,
        IPointer buttons,
        IKeyboard keys,
        DiscretePoint aim,
        bool patchMouseLeave = true,
        PostMessageHover? hover = null)
    {
        var user32 = target.Module("user32.dll");
        var image = target.Read(user32.BaseAddress, user32.ImageSize);

        var addresses = new Dictionary<string, ExportAddress>(StringComparer.Ordinal);

        foreach (var name in PatchedInputSession.PatchedExports)
        {
            var resolved = target.Resolve(user32, name);
            var rva = (uint)(resolved.Address - resolved.Module.BaseAddress);

            if (!_sections.ContainsExecutableCode(image, rva))
            {
                throw new InvalidOperationException(
                    $"{name} resolved to {resolved.Module.FileName}+0x{rva:X}, which is not executable code: " +
                    $"{_sections.Describe(image, rva)}. A stub written there would overwrite data rather " +
                    "than a function, so the session is refused before anything is written.");
            }

            addresses[name] = resolved;
        }

        // A target left patched by a killed session is restored first, or refused by name when no pristine copy exists. All
        // four are checked, because a session may write all four, and a stub saved as "original" would outlive every restore.
        var repaired = _repair.Repair(target, addresses);

        var cursor = _patches.Apply(
            target,
            addresses["GetCursorPos"].Address,
            EntryStubs.ReturnPoint(aim.X, aim.Y).Span,
            "user32!GetCursorPos");

        RemotePatch? recentring = null;
        RemotePatch? mouseLeave = null;

        try
        {
            recentring = _patches.Apply(
                target, addresses["SetCursorPos"].Address, EntryStubs.ReturnTrue.Span, "user32!SetCursorPos");

            if (patchMouseLeave)
            {
                // The head is read from the target rather than assumed, because this is the one patch whose bytes
                // depend on what is already there: it keeps the displaced instructions and moves them.
                var head = target.Read(addresses["TrackMouseEvent"].Address, 8);

                mouseLeave = _patches.Apply(
                    target,
                    addresses["TrackMouseEvent"].Address,
                    EntryStubs.ShiftMouseLeavePatch(head).Span,
                    "user32!TrackMouseEvent");
            }
        }
        catch
        {
            // A half-applied session must not exist: whatever was written is undone in the reverse order, and the
            // caller gets the original failure rather than one about the cleanup.
            mouseLeave?.Restore();
            recentring?.Restore();
            cursor.Restore();

            throw;
        }

        return new PatchedInputSession(new PatchedInputSessionArgs(
            Patches: new SessionPatches(cursor, recentring, mouseLeave),
            KeyState: new KeyStatePatch(target, addresses["GetKeyState"], _patches),
            Buttons: buttons,
            Keys: keys,
            Aim: aim,
            Hover: hover) { Repaired = repaired });
    }
}
