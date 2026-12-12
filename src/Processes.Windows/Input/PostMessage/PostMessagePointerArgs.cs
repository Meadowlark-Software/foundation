using Meadowlark.Foundation.Processes;

namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>A <see cref="PostMessagePointer"/>'s runtime input.</summary>
/// <param name="Window">The window to post to.</param>
/// <param name="Hold">How long a click stays down, or <c>null</c> for the default.</param>
/// <param name="SynchronousButtons">Whether a button is sent and waited for instead of posted.</param>
/// <param name="ButtonUpWParam">
/// What the button-<i>up</i> message carries in <c>wParam</c>. Zero is what the message documents; a
/// non-zero value is for a target that expects another.
/// </param>
internal sealed record PostMessagePointerArgs(
    IWindow Window,
    TimeSpan? Hold = null,
    bool SynchronousButtons = false,
    nint ButtonUpWParam = 0);
