namespace Meadowlark.Foundation.Hosting.Tests;

public sealed class JobPassTests
{
    private static readonly TimeSpan TenMinutes = TimeSpan.FromMinutes(10);

    [Fact]
    public void AfterWaitsTheSameWhateverThePassTook() =>
        Assert.Equal(TenMinutes, JobPass.After(TenMinutes).WaitAfter(TimeSpan.FromMinutes(3)));

    [Fact]
    public void EveryWaitsWhatIsLeftOfTheInterval() =>
        Assert.Equal(TimeSpan.FromMinutes(7), JobPass.Every(TenMinutes).WaitAfter(TimeSpan.FromMinutes(3)));

    [Fact]
    public void EveryRunsAtOnceAfterAPassLongerThanTheInterval() =>
        Assert.Equal(TimeSpan.Zero, JobPass.Every(TenMinutes).WaitAfter(TimeSpan.FromMinutes(12)));

    [Fact]
    public void AgainRunsAtOnce() =>
        Assert.Equal(TimeSpan.Zero, JobPass.Again().WaitAfter(TimeSpan.FromMinutes(3)));
}
