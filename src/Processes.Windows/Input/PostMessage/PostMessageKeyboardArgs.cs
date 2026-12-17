using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>Represents the arguments of a <see cref="PostMessageKeyboard"/>.</summary>
/// <param name="Window">The window to post key messages to.</param>
/// <param name="Holds">The injected keyboard that holds a key, whose key state the target can read.</param>
internal sealed record PostMessageKeyboardArgs(nint Window, IKeyboard Holds);
