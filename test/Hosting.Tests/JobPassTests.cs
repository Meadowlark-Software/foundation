using Meadowlark.Foundation.Hosting.Jobs;

namespace Meadowlark.Foundation.Hosting.Tests;

public sealed class JobPassTests
{
    [Theory]
    [InlineData(JobCadence.After, 10, 3, 10)]
    [InlineData(JobCadence.Every, 10, 3, 7)]
    [InlineData(JobCadence.Every, 10, 12, 0)]
    [InlineData(JobCadence.Again, 0, 3, 0)]
    public void TheWaitFollowsTheCadence(JobCadence cadence, int waitMinutes, int tookMinutes, int expectedMinutes)
    {
        var pass = new JobPass(cadence, TimeSpan.FromMinutes(waitMinutes), null);

        Assert.Equal(TimeSpan.FromMinutes(expectedMinutes), pass.WaitAfter(TimeSpan.FromMinutes(tookMinutes)));
    }

    [Fact]
    public void AnUnknownCadenceIsRefusedByName()
    {
        var pass = new JobPass((JobCadence)42, TimeSpan.Zero, null);

        var error = Assert.Throws<InvalidOperationException>(() => pass.WaitAfter(TimeSpan.Zero));

        Assert.Contains("42", error.Message, StringComparison.Ordinal);
    }
}
