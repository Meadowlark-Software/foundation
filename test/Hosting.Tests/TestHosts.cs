using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Hosting.Tests;

/// <summary>Builds a job host the way the container would, from a job, a board and a clock.</summary>
internal static class TestHosts
{
    public static JobHost<TestJob> Host(
        TestJob job, IJobRecorder board, TimeProvider time, IJobLock? jobLock = null, JobSchedule? schedule = null, JobSettings? settings = null)
    {
        var registration = new JobRegistration<TestJob>(schedule ?? TestJob.Schedule);
        var runner = new JobRunner<TestJob>(registration, new TestScopes(job), board, time, NullLogger<JobRunner<TestJob>>.Instance);
        return new JobHost<TestJob>(
            registration, runner, jobLock ?? new UncontestedJobLock(), time, NullLogger<JobHost<TestJob>>.Instance, Options.Create(settings ?? new JobSettings()));
    }
}
