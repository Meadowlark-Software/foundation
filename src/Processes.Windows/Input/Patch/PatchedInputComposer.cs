using Meadowlark.Foundation.Processes.Windows.Input.PostMessage;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Provides methods that open a <see cref="PatchedInputSession"/> on a target window.</summary>
/// <remarks>
/// Disposing the returned <see cref="PatchedInputSession"/> restores every patch. Patching changes a running program's
/// code, so use it only on a program you may change; security software may block or report it.
/// </remarks>
public sealed class PatchedInputComposer
{
    private readonly PostMessageInputComposer _posted;
    private readonly IInputPatcher _sessions;

    /// <summary>Initializes a new instance of the <see cref="PatchedInputComposer"/> class.</summary>
    /// <param name="posted">The composer that builds the posted input the patches aim.</param>
    /// <param name="sessions">The patcher that applies the patches.</param>
    public PatchedInputComposer(PostMessageInputComposer posted, IInputPatcher sessions)
    {
        _posted = posted;
        _sessions = sessions;
    }

    /// <summary>Opens a window's process for writing and patches it.</summary>
    /// <param name="processes">The opener that opens the process for writing.</param>
    /// <param name="window">The target window.</param>
    /// <param name="aim">The cursor position the target reads initially.</param>
    /// <param name="hold">
    /// How long a click holds its button down, or <see langword="null"/> for <see cref="InputConstants.DefaultHold"/>.
    /// </param>
    /// <param name="patchMouseLeave">
    /// <see langword="true"/> to also clear <c>TME_LEAVE</c> in calls to <c>TrackMouseEvent</c>; otherwise,
    /// <see langword="false"/>.
    /// </param>
    /// <param name="sendHoverPair">
    /// <see langword="true"/> to send hit-test and set-cursor messages before each move; otherwise, <see langword="false"/>.
    /// </param>
    /// <returns>A session that, when it is disposed, restores every patch and then closes the process.</returns>
    /// <remarks>If the patches cannot be applied, the process is closed before the exception propagates.</remarks>
    public PatchedInputSession Open(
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
            var session = For(writable, window, aim, hold, patchMouseLeave, sendHoverPair);
            session.CloseWhenRestored(writable);

            return session;
        }
        catch
        {
            writable.Dispose();

            throw;
        }
    }

    /// <summary>Patches a process that is already open for writing.</summary>
    /// <param name="target">The target, opened with <see cref="IRemoteProcessOpener.OpenForWrite"/>.</param>
    /// <param name="window">The target window, which button messages are posted to.</param>
    /// <param name="aim">The cursor position the target reads initially.</param>
    /// <param name="hold">
    /// How long a click holds its button down, or <see langword="null"/> for <see cref="InputConstants.DefaultHold"/>.
    /// </param>
    /// <param name="patchMouseLeave">
    /// <see langword="true"/> to also clear <c>TME_LEAVE</c> in calls to <c>TrackMouseEvent</c>; otherwise,
    /// <see langword="false"/>.
    /// </param>
    /// <param name="sendHoverPair">
    /// <see langword="true"/> to send hit-test and set-cursor messages before each move; otherwise, <see langword="false"/>.
    /// </param>
    /// <returns>
    /// A session that restores every patch when it is disposed. The caller disposes <paramref name="target"/> after it.
    /// </returns>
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
