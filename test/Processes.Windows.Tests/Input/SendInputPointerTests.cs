using Meadowlark.Foundation.Processes.Windows.Input.SendInput;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Tests the check of the hold, the only part of the pointer and keyboard testable without a target.</summary>
/// <remarks>
/// With no time between them, the target may miss both the down and the up, so the hold must be positive.
/// </remarks>
public sealed class SendInputPointerTests
{
    private static readonly TimeProvider Tasks = TimeProvider.System;
    private static readonly SendInputApi SendInput = new(Tasks);

    [Fact]
    public void APointerWhoseHoldIsNegativeIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SendInputPointer(SendInput, Tasks, TimeSpan.FromMilliseconds(-40)));
    }

    [Fact]
    public void APointerWhoseHoldIsZeroIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SendInputPointer(SendInput, Tasks, TimeSpan.Zero));
    }

    [Fact]
    public async Task AKeyboardWhoseHoldIsNotPositiveIsRejected()
    {
        var keyboard = new SendInputKeyboard(SendInput);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => keyboard.Press(InputKey.Tab, TimeSpan.Zero).AsTask());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => keyboard.Press(InputKey.Tab, TimeSpan.FromMilliseconds(-40)).AsTask());
    }
}
