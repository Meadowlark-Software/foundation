using Meadowlark.Foundation.Processes.Windows.Input.PostMessage;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Patches a target's input exports and returns the <see cref="PatchedInputSession"/> that restores them.</summary>
public interface IInputPatcher
{
    /// <summary>Patches a target so that a posted click can be aimed at it.</summary>
    /// <param name="target">An open target obtained from <see cref="IRemoteProcessOpener.OpenForWrite"/>.</param>
    /// <param name="buttons">The transport that delivers the button — the posted pointer, unchanged.</param>
    /// <param name="keys">The transport that delivers the posted key events, which the returned keyboard wraps.</param>
    /// <param name="aim">Where the target should believe the cursor is.</param>
    /// <param name="patchMouseLeave">
    /// Whether to strip <c>TME_LEAVE</c> from <c>TrackMouseEvent</c> as well; <c>false</c> separates "the target reads its own
    /// cursor" from "only while it believes the mouse is inside".
    /// </param>
    /// <param name="hover">
    /// The hit-test/set-cursor pair sent before every move, or <c>null</c> for the stub-and-move pair
    /// alone, so a diagnostic can attribute a reading to one mechanism.
    /// </param>
    /// <returns>A session that restores every patch when it is disposed.</returns>
    /// <remarks>
    /// Each address must lie in a section the image marks executable, and the relocating patch must find a relocatable head;
    /// both refusals name what they found.
    /// </remarks>
    PatchedInputSession Apply(
        RemoteProcess target,
        IPointer buttons,
        IKeyboard keys,
        DiscretePoint aim,
        bool patchMouseLeave = true,
        PostMessageHover? hover = null);
}
