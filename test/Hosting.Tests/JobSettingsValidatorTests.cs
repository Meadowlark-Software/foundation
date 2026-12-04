namespace Meadowlark.Foundation.Hosting.Tests;

public sealed class JobSettingsValidatorTests
{
    private const string Misspelt = "tset";

    private readonly JobSettingsValidator _validator = new([TestJob.Schedule, JobHostPassTests.SlowJob.Schedule]);

    [Fact]
    public void SwitchingOffARegisteredJobIsAccepted() =>
        Assert.True(_validator.Validate(null, new JobSettings { Off = [TestJob.JobName] }).Succeeded);

    [Fact]
    public void ANameNoJobHasIsRefusedAlongsideTheNamesThatExist()
    {
        var result = _validator.Validate(null, new JobSettings { Off = [Misspelt] });

        Assert.True(result.Failed);
        Assert.Equal($"Jobs:Off names {Misspelt}, which no registered job has; expected one of: slow, test.", result.FailureMessage);
    }
}
