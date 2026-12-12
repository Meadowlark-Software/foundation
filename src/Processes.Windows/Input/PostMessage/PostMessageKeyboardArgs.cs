using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>A <see cref="PostMessageKeyboard"/>'s runtime input.</summary>
/// <param name="Window">The window posted key messages are addressed to.</param>
/// <param name="Holds">
/// The keyboard a <i>hold</i> goes through — the injected one, whose key state the target can read.
/// Required rather than an optional fallback: a hold that silently posted instead would be exactly
/// the defect this split exists to close.
/// </param>
internal sealed record PostMessageKeyboardArgs(nint Window, IKeyboard Holds);
