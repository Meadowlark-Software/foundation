# Meadowlark.Foundation.Jobs

Scheduled and run-once background jobs for the .NET generic host, with a status board, a lock that runs each job in one
process, and step timings.

Register jobs on the `IHostApplicationBuilder`. Each method also has an `IServiceCollection` overload in
`Meadowlark.Foundation.Jobs.DependencyInjection`, for libraries.

## Scheduled jobs

Implement `IScheduledJob` and register it with a `JobSchedule`:

```csharp
builder.AddScheduledJob<MarketSweeper>(new JobSchedule
{
    Name = "market-sweeper",
    Description = "Removes expired listings.",
    RetryAfterFailure = TimeSpan.FromMinutes(2),
});
```

The job is resolved from a new scope for each pass, so keep state between passes in a singleton it depends on. Each pass
returns `JobPass.After`, `JobPass.Every`, or `JobPass.Again` to say when the next pass runs. The host waits
`StartDelay`, runs the job's `StartAsync`, then runs passes. A failed pass is logged, recorded, and retried after
`RetryAfterFailure`. Override `WaitBeforePass` to delay passes, such as during a maintenance window.

`IJobBoard.Snapshot()` returns each job's status, for a status page. The `Meadowlark.Foundation.Jobs` meter counts passes
in `meadowlark.job.passes`, tagged by job and outcome (`succeeded` or `failed`), and records their duration in seconds
in `meadowlark.job.pass.duration`.

While `ApiDocumentBuild.IsRunning` (from `Meadowlark.Foundation.Hosting`) is true, scheduled jobs are registered but
never run and are not on the board.

## Running in one process

When a service runs several processes, each job runs in only one of them. The process that holds the job's `IJobLock`
runs it, and checks before each pass that it still holds it. The other processes show `HeldElsewhere` on their boards
and try again every `RetryWhileHeldElsewhere` (30 seconds by default). A process that cannot reach the lock, such as
during a database outage, logs the failure, shows `LockUnreachable`, and tries again at the same interval.

A process that takes over a job runs `StartAsync` and its first pass immediately. Only the process that holds a job runs
its `StopAsync`.

`AddJobsServices` registers a lock that grants every job to every process, for a service that runs as one process.
`AddPostgresJobLock` in `Meadowlark.Foundation.Persistence.Postgres` replaces it with a Postgres advisory lock.

## Configuration

The `Jobs` configuration section disables jobs and overrides their timings. It is read automatically when a job is
registered.

- **Disable a job** with `Jobs:<name>:Enabled=false`, such as `Jobs__market-sweeper__Enabled=false`, or with its name in
  `Jobs:Off`, such as `Jobs__Off__0=market-sweeper`. Prefer the first: .NET merges lists by position, so `Jobs:Off:0` in a
  local settings file replaces the base file's first entry instead of adding to it. Settings can disable a job but
  never enable one. A job whose `JobSchedule.Enabled` is `false` is also disabled.
- **Override timings** with `Jobs:<name>:StartDelay`, `StartJitter`, `RetryAfterFailure`, or `RetryWhileHeldElsewhere`,
  such as `Jobs__market-sweeper__RetryAfterFailure=00:02:00`. This works for any job, including the packages' own, such
  as `session-sweeper`. `StartJitter` adds a random delay up to its value, so jobs do not all start at once. The board
  shows the timings in effect.

The host fails to start if a setting names a job that is not registered, if `Enabled` is not a Boolean, or if a timing
is not a valid time, is negative, or is a retry of zero. Other keys under a job's name are ignored.

## Run-once jobs

Implement `IRunOnceJob` and register it with `builder.AddRunOnceJob<TJob>()`. The host runs it once in its own scope,
then stops. If it throws, the host's `Run` rethrows, so the process exits with a nonzero code. A host can have only one
run-once job.

## Step timings

`IStepTimer.Start` times the steps of a run and logs them as one line when the run is disposed: at Information if the run
was slow, otherwise at Debug. Code called within a run can start a section, and `MarkCurrent` marks a step of whatever
run is current in the async flow.

`StepTimings.Steps` lists the steps marked so far as `TimedStep` values. To test the steps a service marks, resolve
`IStepTimer` from a container built with `AddJobsServices`, start a run, call the service, and read the run's `Steps`.

## Time

Jobs get the time from the registered `TimeProvider`; `AddJobsServices` registers `TimeProvider.System` if none is
registered. Tests use `FakeTimeProvider`.
