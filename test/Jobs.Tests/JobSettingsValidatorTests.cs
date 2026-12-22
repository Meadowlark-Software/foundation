namespace Meadowlark.Foundation.Jobs.Tests;

public sealed class JobSettingsValidatorTests
{
    private readonly JobSettingsValidator _validator = new([TestJob.Schedule, JobHostPassTests.SlowJob.Schedule]);

    [Fact]
    public void SwitchingOffARegisteredJobIsAccepted()
    {
        var settings = new JobSettings { EnabledByJob = new Dictionary<string, string>(StringComparer.Ordinal) { [TestJob.JobName] = "false" } };

        Assert.True(_validator.Validate(null, settings).Succeeded);
    }
}
