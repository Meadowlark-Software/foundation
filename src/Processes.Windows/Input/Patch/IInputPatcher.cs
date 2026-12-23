using Meadowlark.Foundation.Processes.Windows.Input.PostMessage;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Defines a method that patches a target's input functions.</summary>
public interface IInputPatcher
{
    /// <summary>Patches a target's input functions so that it reads the cursor position and keys that posted messages mean.</summary>
    /// <param name="target">The target, opened with <see cref="IRemoteProcessOpener.OpenForWrite"/>.</param>
    /// <param name="buttons">The posted pointer that sends button messages.</param>
    /// <param name="keys">The posted keyboard that the session's keyboard wraps.</param>
    /// <param name="aim">The cursor position the target reads initially.</param>
    /// <param name="patchMouseLeave">
    /// <see langword="true"/> to also clear <c>TME_LEAVE</c> in calls to <c>TrackMouseEvent</c>; otherwise,
    /// <see langword="false"/>.
    /// </param>
    /// <param name="hover">The hover messages to send before each move, or <see langword="null"/> to send none.</param>
    /// <returns>A session that restores every patch when it is disposed.</returns>
    /// <exception cref="InvalidOperationException">
    /// A function to patch is not in an executable section, or is still patched by a terminated session and cannot be
    /// restored.
    /// </exception>
    /// <exception cref="PeImageException">The head of <c>TrackMouseEvent</c> cannot be relocated.</exception>
    PatchedInputSession Apply(
        RemoteProcess target,
        IPointer buttons,
        IKeyboard keys,
        DiscretePoint aim,
        bool patchMouseLeave = true,
        PostMessageHover? hover = null);
}
