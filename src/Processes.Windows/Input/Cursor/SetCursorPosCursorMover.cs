using System.ComponentModel;
using System.Runtime.InteropServices;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Input.Cursor;

/// <summary>
/// Moves the cursor by setting it outright, which needs no foreground window and emits no input event.
/// </summary>
/// <remarks>
/// <para>
/// Works whatever holds focus, unlike an injected move. Not the default: a program that tracks the mouse from input
/// events ignores a set position, so this is registered as itself, for a caller that asks for it.
/// </para>
/// <para>
/// Both calls throw <see cref="Win32Exception"/> rather than returning a default, since a move that silently read (0,0)
/// would look like the target moving the cursor.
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
