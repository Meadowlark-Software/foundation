using Meadowlark.Foundation.Processes.Input;
namespace Meadowlark.Foundation.Processes.Tests.Input;

/// <summary>Pins the one number the input mechanism is tuned by, at the only place it can be pinned without a target.</summary>
/// <remarks>
/// The click itself is not tested here: a pointer test would test a substitute rather than the OS, or need a target.
/// </remarks>
public sealed class InputConstantsTests
{
    [Fact]
    public void TheDefaultHoldIsAtLeastOnePollOfAProgramThatPolls25TimesASecond()
    {
        // A program that polls its input may miss a down/up pair that falls between two polls.
        var pollMilliseconds = 1000.0 / 25.0;

        Assert.True(InputConstants.DefaultHold.TotalMilliseconds >= pollMilliseconds);
    }
}
