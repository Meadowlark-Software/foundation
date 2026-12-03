namespace Meadowlark.Foundation.Architecture.Tests;

public sealed class SealedCheckTests
{
    private static readonly string UnsealedName = typeof(Samples.Unsealed).FullName!; // FullName is null only for generic parameters.

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AnUnsealedClassIsAViolation()
    {
        var result = await new SealedCheck([typeof(Samples.Unsealed), typeof(Samples.Sealed)], []).RunAsync(Token);

        Assert.Equal(UnsealedName, Assert.Single(result.Violations).Subject);
    }

    [Fact]
    public async Task SealedClassesPassAndAbstractAndStaticClassesAreNotInspected()
    {
        var result = await new SealedCheck([typeof(Samples.Sealed), typeof(Samples.Abstract), typeof(Samples.StaticHelpers)], [])
            .RunAsync(Token);

        Assert.True(result.Passed);
        Assert.Equal([typeof(Samples.Sealed).FullName!], result.Inspected); // A nested class has a full name.
    }

    [Fact]
    public async Task AListedExceptionIsNotReported()
    {
        var result = await new SealedCheck([typeof(Samples.Unsealed)], [UnsealedName]).RunAsync(Token);

        Assert.True(result.Passed);
    }

    [Fact]
    public async Task AnExceptionThatNoLongerAppliesIsReported()
    {
        var result = await new SealedCheck([typeof(Samples.Sealed)], [UnsealedName]).RunAsync(Token);

        Assert.Contains("no longer breaks the rule", Assert.Single(result.Violations).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ACheckThatInspectedNothingDoesNotPass()
    {
        var result = await new SealedCheck([], []).RunAsync(Token);

        Assert.Empty(result.Violations);
        Assert.False(result.Passed);
    }
}
