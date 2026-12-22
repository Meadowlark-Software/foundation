using Meadowlark.Foundation.Architecture.Xunit;
using Xunit.Sdk;

namespace Meadowlark.Foundation.Architecture.Tests;

public sealed class ArchitectureAssertTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task APassingCheckDoesNotFail()
    {
        await ArchitectureAssert.PassesAsync(
            new RegistrationCheck(
                [typeof(Samples.IBehavior), typeof(Samples.RegisteredBehavior)], services => Samples.AddSampleServices(services), []),
            Token);
    }

    [Fact]
    public async Task ACheckThatInspectedNothingFails()
    {
        var failure = await Assert.ThrowsAsync<FailException>(
            () => ArchitectureAssert.PassesAsync(new RegistrationCheck([], _ => { }, []), Token));

        Assert.Contains("inspected nothing", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFailureListsEachViolation()
    {
        var failure = await Assert.ThrowsAsync<FailException>(
            () => ArchitectureAssert.PassesAsync(
                new RegistrationCheck(
                    [typeof(Samples.IBehavior), typeof(Samples.UnregisteredBehavior)],
                    services => Samples.AddSampleServices(services),
                    []),
                Token));

        Assert.Contains(
            $"  {typeof(Samples.UnregisteredBehavior).FullName}: is a behavior type, but the registration method does not register it",
            failure.Message,
            StringComparison.Ordinal);
    }
}
