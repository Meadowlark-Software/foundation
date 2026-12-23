using Meadowlark.Foundation.Processes.Input;
namespace Meadowlark.Foundation.Processes.Tests.Input;

/// <summary>Tests the default hold time.</summary>
/// <remarks>The click itself is not tested here, because that needs a target process.</remarks>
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
