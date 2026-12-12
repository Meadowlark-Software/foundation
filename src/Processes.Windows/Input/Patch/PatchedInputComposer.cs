using Meadowlark.Foundation.Processes;
using Meadowlark.Foundation.Processes.Windows.Input.PostMessage;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>
/// Builds the patched transport for one target: a session plus the pointer and keyboard that act through it.
/// </summary>
/// <remarks>
/// Chosen by asking for this composer, not by a second <see cref="IPointer"/> registration, which would be a silent
/// last-one-wins choice. Disposing the returned <see cref="PatchedInputSession"/> restores every patch.
/// </remarks>
public sealed class PatchedInputComposer
{
    private readonly PostMessageInputComposer _posted;
    private readonly IInputPatcher _sessions;

    /// <summary>Creates the composer.</summary>
    /// <param name="posted">Builds the posted transport the patches aim.</param>
    /// <param name="sessions">Applies the patches.</param>
    public PatchedInputComposer(PostMessageInputComposer posted, IInputPatcher sessions)
    {
        _posted = posted;
        _sessions = sessions;
    }

    /// <summary>Opens the window's process for write and applies the session's patches to it.</summary>
    /// <param name="processes">How the target is opened for write.</param>
    /// <param name="window">The target's window.</param>
    /// <param name="aim">Where the target should believe the cursor is.</param>
    /// <param name="hold">How long a click stays down; the default is <see cref="InputConstants.DefaultHold"/>.</param>
    /// <param name="patchMouseLeave">Whether the session also strips <c>TME_LEAVE</c>.</param>
    /// <param name="sendHoverPair">Whether every move also sends the hit-test/set-cursor pair.</param>
    /// <returns>The open process and the session, both the caller's to dispose.</returns>
    /// <remarks>The process is closed here if the session cannot be applied, because it has no finalizer.</remarks>
    public (RemoteProcess Writable, PatchedInputSession Session) Open(
        IRemoteProcessOpener processes,
        IWindow window,
        DiscretePoint aim,
        TimeSpan? hold = null,
        bool patchMouseLeave = true,
        bool sendHoverPair = false)
    {
        var writable = processes.OpenForWrite(RemoteProcess.ProcessIdOf(window.Handle));

        try
        {
            return (writable, For(writable, window, aim, hold, patchMouseLeave, sendHoverPair));
        }
        catch
        {
            writable.Dispose();

            throw;
        }
    }

    /// <summary>
    /// Applies the session's patches to <paramref name="target"/> and returns the aimable transport.
    /// </summary>
    /// <param name="target">An open target obtained from <see cref="IRemoteProcessOpener.OpenForWrite"/>.</param>
    /// <param name="window">The target's window, which the button transport posts to.</param>
    /// <param name="aim">Where the target should believe the cursor is.</param>
    /// <param name="hold">How long a click stays down; the default is <see cref="InputConstants.DefaultHold"/>.</param>
    /// <param name="patchMouseLeave">
    /// Whether the session also strips <c>TME_LEAVE</c> from <c>TrackMouseEvent</c>; <c>false</c> asks for the position half
    /// alone.
    /// </param>
    /// <param name="sendHoverPair">
    /// Whether every move also sends the hit-test/set-cursor pair. Off by default, so the stub can be measured
    /// without it.
    /// </param>
    /// <returns>A session that restores every patch when it is disposed.</returns>
    /// <remarks>
    /// Opening for write is the caller's decision, not a side effect. The session re-checks each export against the image's
    /// executable sections before writing.
    /// </remarks>
    public PatchedInputSession For(
        RemoteProcess target,
        IWindow window,
        DiscretePoint aim,
        TimeSpan? hold = null,
        bool patchMouseLeave = true,
        bool sendHoverPair = false)
    {
        var posted = _posted.For(window, hold ?? InputConstants.DefaultHold);

        return _sessions.Apply(
            target,
            posted.Pointer,
            posted.Keyboard,
            aim,
            patchMouseLeave,
            sendHoverPair ? _posted.HoverFor(window) : null);
    }
}
