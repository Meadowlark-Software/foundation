using System.Diagnostics.CodeAnalysis;
using Meadowlark.Foundation.Processes.Input;
namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>
/// A pointer and a keyboard over the same window, built together so a caller cannot post keys to one
/// window and clicks to another.
/// </summary>
[SuppressMessage(
    "Naming",
    "CA1720:Identifier contains type name",
    Justification = "Pointer is the mouse pointer, a domain word rather than a type name.")]
public sealed record PostMessageInput(IPointer Pointer, IKeyboard Keyboard);
