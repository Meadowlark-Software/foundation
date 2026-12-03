using Meadowlark.Foundation.Architecture.Xunit;
using Xunit.Sdk;

namespace Meadowlark.Foundation.Architecture.Tests;

public sealed class ArchitectureAssertTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task APassingCheckDoesNotFail()
    {
        await ArchitectureAssert.PassesAsync(new SealedCheck([typeof(Samples.Sealed)], []), Token);
    }

    [Fact]
    public async Task ACheckThatInspectedNothingFails()
    {
        var failure = await Assert.ThrowsAsync<FailException>(
            () => ArchitectureAssert.PassesAsync(new SealedCheck([], []), Token));

        Assert.Contains("inspected nothing", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFailureListsEachViolation()
    {
        var failure = await Assert.ThrowsAsync<FailException>(
            () => ArchitectureAssert.PassesAsync(new SealedCheck([typeof(Samples.Unsealed)], []), Token));

        Assert.Contains(typeof(Samples.Unsealed).FullName!, failure.Message, StringComparison.Ordinal); // A nested class has a full name.
    }
}
