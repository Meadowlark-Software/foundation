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
        var images = new Dictionary<nint, byte[]>();
        var addresses = new Dictionary<string, ExportAddress>(StringComparer.Ordinal);

        foreach (var name in PatchedInputSession.PatchedExports)
        {
            var resolved = target.Resolve(user32, name);
            var rva = (uint)(resolved.Address - resolved.Module.BaseAddress);

            // An export can be forwarded to another module, whose own sections then say what is at the address.
            if (!images.TryGetValue(resolved.Module.BaseAddress, out var image))
            {
                image = target.Read(resolved.Module.BaseAddress, resolved.Module.ImageSize);
                images.Add(resolved.Module.BaseAddress, image);
            }

            if (!_sections.ContainsExecutableCode(image, rva))
            {
                throw new InvalidOperationException(
                    $"{name} resolved to {resolved.Module.FileName}+0x{rva:X}, which is not executable code: " +
                    $"{_sections.Describe(image, rva)}. Nothing was written.");
            }

            addresses[name] = resolved;
        }

        // Restore what a terminated session left patched before saving any original bytes; otherwise, a stub would be saved
        // as the original and outlive every restore. All four exports are checked, because a session may patch all four.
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
                // This is the only patch that depends on the target's code: it relocates the instructions it displaces.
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
            // Undo the patches already applied, in reverse order, so that the target is not left partly patched.
            PatchRestore.All(() => mouseLeave?.Restore(), () => recentring?.Restore(), cursor.Restore);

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
