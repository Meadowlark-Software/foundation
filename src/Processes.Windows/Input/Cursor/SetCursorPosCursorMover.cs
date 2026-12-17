using System.ComponentModel;
using System.Runtime.InteropServices;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.Cursor;

/// <summary>Provides a cursor mover that sets the cursor position directly, without an input event.</summary>
/// <remarks>
/// <para>
/// Unlike an injected move, it works whichever window has focus. A program that tracks the mouse from input events
/// ignores a position set this way, so this class is registered as itself rather than as <see cref="ICursorMover"/>.
/// </para>
/// <para>
/// <see cref="Position"/> and <see cref="MoveTo"/> throw <see cref="Win32Exception"/> when Windows fails the call.
/// </para>
/// </remarks>
public sealed class SetCursorPosCursorMover : ICursorMover
{
    /// <inheritdoc />
    public DiscretePoint Position =>
        CursorNativeApi.GetCursorPos(out var point)
            ? new DiscretePoint(point.X, point.Y)
            : throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                "GetCursorPos failed; the cursor's position is unknown.");

    /// <inheritdoc />
    public ValueTask MoveTo(DiscretePoint screen)
    {
        if (!CursorNativeApi.SetCursorPos(screen.X, screen.Y))
        {
            throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                $"SetCursorPos refused ({screen.X},{screen.Y}); the cursor is not where the move asked for it.");
        }

        return ValueTask.CompletedTask;
    }
}
