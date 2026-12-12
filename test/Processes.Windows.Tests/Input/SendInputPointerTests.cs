using Meadowlark.Foundation.Processes.Windows.Input.SendInput;
using Meadowlark.Foundation.Platform;
using Meadowlark.Foundation.Processes.Input;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Pins the one part of the pointer and keyboard reachable without a target: the guard on the hold.</summary>
/// <remarks>
/// A down/up pair with no time between is a pair the target may not see, so a hold that is not positive is refused.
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
