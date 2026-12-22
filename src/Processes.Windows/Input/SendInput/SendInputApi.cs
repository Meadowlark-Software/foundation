using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;

namespace Meadowlark.Foundation.Processes.Windows.Input.SendInput;

/// <summary>Implements <see cref="ISendInputApi"/> with one <c>SendInput</c> call per event.</summary>
internal sealed class SendInputApi : ISendInputApi
{
    private readonly TimeProvider _timeProvider;

    public SendInputApi(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public DiscretePoint CursorPosition => SendInputNativeApi.GetCursorPos(out var point) ? new DiscretePoint(point.X, point.Y) : throw new Win32Exception(
        Marshal.GetLastWin32Error(), "GetCursorPos could not read the cursor's position.");

    public ValueTask MoveTo(DiscretePoint screen)
    {
        // MOUSEEVENTF_ABSOLUTE maps the virtual desktop to 0-65535, so the position is rounded to about a pixel.
        var origin = new Point(
            SendInputNativeApi.GetSystemMetrics(SendInputConstants.SmXVirtualScreen),
            SendInputNativeApi.GetSystemMetrics(SendInputConstants.SmYVirtualScreen));
        var width = SendInputNativeApi.GetSystemMetrics(SendInputConstants.SmCxVirtualScreen);
        var height = SendInputNativeApi.GetSystemMetrics(SendInputConstants.SmCyVirtualScreen);

        if (width <= 0 || height <= 0)
        {
            throw new InvalidOperationException(
                $"The cursor cannot be moved, because the virtual desktop reports a size of {width}x{height}.");
        }

        var normalizedX = (int)Math.Round((screen.X - origin.X) * 65535.0 / Math.Max(1, width - 1));
        var normalizedY = (int)Math.Round((screen.Y - origin.Y) * 65535.0 / Math.Max(1, height - 1));

        var inputs = new SendInputNativeApi.Input[1];
        inputs[0].Type = SendInputConstants.InputMouse;
        inputs[0].Union.Mouse = new SendInputNativeApi.MouseInput
        {
            X = normalizedX,
            Y = normalizedY,
            // Without VIRTUALDESK, Windows maps the coordinates to the primary monitor only.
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

    /// <inheritdoc />
    public async ValueTask TapKey(int virtualKey, TimeSpan hold)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(virtualKey);

        await InjectKey(virtualKey, keyUp: false);
        await Task.Delay(hold, _timeProvider);
        await InjectKey(virtualKey, keyUp: true);
    }

    private static ValueTask Send(SendInputNativeApi.Input[] inputs, string what)
    {
        var injected = SendInputNativeApi.SendInput(1, inputs, Marshal.SizeOf<SendInputNativeApi.Input>());

        if (injected != 1)
        {
            throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                $"SendInput inserted {injected} of 1 events for {what}. This usually means that the target's window runs " +
                "at a higher integrity level than this process.");
        }

        return ValueTask.CompletedTask;
    }
}
