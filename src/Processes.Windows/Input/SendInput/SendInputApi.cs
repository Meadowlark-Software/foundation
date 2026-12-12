using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;

namespace Meadowlark.Foundation.Processes.Windows.Input.SendInput;

/// <summary>
/// The Windows implementation of <see cref="ISendInputApi"/>: one <c>SendInput</c> call per
/// event, and a failure naming what was refused when the OS takes fewer than all of them.
/// </summary>
internal sealed class SendInputApi : ISendInputApi
{
    private readonly TimeProvider _timeProvider;

    public SendInputApi(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public DiscretePoint CursorPosition => SendInputNativeApi.GetCursorPos(out var point) ? new DiscretePoint(point.X, point.Y) : throw new Win32Exception(
        Marshal.GetLastWin32Error(), "GetCursorPos failed; the cursor's position is unknown.");

    public ValueTask MoveTo(DiscretePoint screen)
    {
        // An injected move, not SetCursorPos, which generates no input event a program reading raw input would see.
        //
        // MOUSEEVENTF_ABSOLUTE uses 0-65535 of the virtual desktop, so the position rounds to about a pixel; callers read the
        // round trip back rather than assuming it.
        var origin = new Point(
            SendInputNativeApi.GetSystemMetrics(SendInputConstants.SmXVirtualScreen),
            SendInputNativeApi.GetSystemMetrics(SendInputConstants.SmYVirtualScreen));
        var width = SendInputNativeApi.GetSystemMetrics(SendInputConstants.SmCxVirtualScreen);
        var height = SendInputNativeApi.GetSystemMetrics(SendInputConstants.SmCyVirtualScreen);

        if (width <= 0 || height <= 0)
        {
            throw new InvalidOperationException(
                $"The virtual desktop reports {width}x{height}; there is nowhere to move the cursor.");
        }

        var normalizedX = (int)Math.Round((screen.X - origin.X) * 65535.0 / Math.Max(1, width - 1));
        var normalizedY = (int)Math.Round((screen.Y - origin.Y) * 65535.0 / Math.Max(1, height - 1));

        var inputs = new SendInputNativeApi.Input[1];
        inputs[0].Type = SendInputConstants.InputMouse;
        inputs[0].Union.Mouse = new SendInputNativeApi.MouseInput
        {
            X = normalizedX,
            Y = normalizedY,
            // VIRTUALDESK is not optional on a multi-monitor machine: without it the absolute
            // coordinates are mapped against the primary monitor only, so the fraction would mean
            // the first screen rather than the whole desktop.
            Flags = SendInputConstants.MouseEventMove | SendInputConstants.MouseEventAbsolute
                | SendInputConstants.MouseEventVirtualDesk | SendInputConstants.MouseEventMoveNoCoalesce,
        };

        return Send(inputs, $"move to ({screen.X},{screen.Y})");
    }

    public ValueTask Inject(uint flag, string what)
    {
        var inputs = new SendInputNativeApi.Input[1];
        inputs[0].Type = SendInputConstants.InputMouse;
        inputs[0].Union.Mouse = new SendInputNativeApi.MouseInput { Flags = flag };

        return Send(inputs, what);
    }

    public ValueTask InjectKey(int virtualKey, bool keyUp)
    {
        const uint KeyEventKeyUp = 0x0002;

        var inputs = new SendInputNativeApi.Input[1];
        inputs[0].Type = SendInputConstants.InputKeyboard;
        inputs[0].Union.Keyboard = new SendInputNativeApi.KeyboardInput
        {
            VirtualKey = (ushort)virtualKey,
            ScanCode = (ushort)SendInputNativeApi.MapVirtualKey((uint)virtualKey, SendInputNativeApi.MapvkVkToVsc),
            Flags = keyUp ? KeyEventKeyUp : 0,
        };

        return Send(inputs, keyUp ? $"key {virtualKey} up" : $"key {virtualKey} down");
    }

    /// <summary>
    /// Presses and releases a key by its virtual-key code.
    /// </summary>
    public async ValueTask TapKey(int virtualKey, TimeSpan hold)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(virtualKey);

        await InjectKey(virtualKey, keyUp: false);
        await Task.Delay(hold, _timeProvider);
        await InjectKey(virtualKey, keyUp: true);
    }

    private static ValueTask Send(SendInputNativeApi.Input[] inputs, string what)
    {
        // SendInput returns how many events it inserted; anything but 1 means the input did not
        // reach the OS, and silently continuing would report a move that was never issued.
        var injected = SendInputNativeApi.SendInput(1, inputs, Marshal.SizeOf<SendInputNativeApi.Input>());

        if (injected != 1)
        {
            throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                $"SendInput inserted {injected} of 1 events for {what}; the input did not reach the OS. " +
                "A blocked SendInput is usually UIPI: this process must not be at a lower integrity " +
                "level than the target's window.");
        }

        return ValueTask.CompletedTask;
    }
}
