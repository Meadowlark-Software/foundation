using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Hosting.Tests;

internal static class TestHosts
{
    public static JobHost<TestJob> Host(
        TestJob job,
        IJobRecorder board,
        TimeProvider time,
        IJobLock? jobLock = null,
        JobSchedule? schedule = null,
        JobSettings? settings = null,
        RecordingLogger? log = null)
    {
        var registration = new JobRegistration<TestJob>(schedule ?? TestJob.Schedule);
        var runner = new JobRunner<TestJob>(registration, new TestScopes(job), board, new HostingMetrics(null), time, NullLogger<JobRunner<TestJob>>.Instance);
        return new JobHost<TestJob>(
            registration,
            runner,
            jobLock ?? new UncontestedJobLock(),
            time,
            log is null ? NullLogger<JobHost<TestJob>>.Instance : new CategoryLogger<JobHost<TestJob>>(log),
            Options.Create(settings ?? new JobSettings()));
    }
}
