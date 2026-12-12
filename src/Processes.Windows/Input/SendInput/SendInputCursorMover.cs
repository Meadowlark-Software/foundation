using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.SendInput;

/// <summary>
/// Moves the cursor by injecting an absolute move, as <see cref="SendInputPointer"/> does.
/// </summary>
/// <remarks>So a move and a click use the same mechanism.</remarks>
internal sealed class SendInputCursorMover : ICursorMover
{
    private readonly ISendInputApi _sendInput;

    public SendInputCursorMover(ISendInputApi sendInput) => _sendInput = sendInput;

    /// <inheritdoc />
    public DiscretePoint Position => _sendInput.CursorPosition;

    /// <inheritdoc />
    public ValueTask MoveTo(DiscretePoint screen) => _sendInput.MoveTo(screen);
}
