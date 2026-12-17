namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>Represents the arguments of a <see cref="PostMessagePointer"/>.</summary>
/// <param name="Window">The window to post to.</param>
/// <param name="Hold">How long a click holds its button down, or <see langword="null"/> for the default.</param>
/// <param name="SynchronousButtons">Whether button messages are sent and waited for instead of posted.</param>
/// <param name="ButtonUpWParam">
/// The <c>wParam</c> of a button-up message. Windows documents zero; another value is for a target that expects it.
/// </param>
internal sealed record PostMessagePointerArgs(
    IWindow Window,
    TimeSpan? Hold = null,
    bool SynchronousButtons = false,
    nint ButtonUpWParam = 0);
