using System.Diagnostics.CodeAnalysis;
using Meadowlark.Foundation.Processes.Input;
namespace Meadowlark.Foundation.Processes.Windows.Input.PostMessage;

/// <summary>Represents a pointer and a keyboard that post input to the same window.</summary>
/// <param name="Pointer">The pointer that posts mouse messages to the window.</param>
/// <param name="Keyboard">The keyboard that posts key messages to the window.</param>
[SuppressMessage(
    "Naming",
    "CA1720:Identifier contains type name",
    Justification = "Pointer is the mouse pointer, a domain word rather than a type name.")]
public sealed record PostMessageInput(IPointer Pointer, IKeyboard Keyboard);
