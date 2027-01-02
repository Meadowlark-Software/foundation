namespace Meadowlark.Foundation.Processes.Tests;

public sealed class MemoryReaderTests
{
    // The interface declared its own Dispose, so a using statement on what OpenReader returns did not compile.
    [Fact]
    public void AReaderCanBeDisposedByAUsingStatement() =>
        Assert.True(typeof(IDisposable).IsAssignableFrom(typeof(IMemoryReader)));
}
