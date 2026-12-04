# Meadowlark.Foundation.Hosting

Background work for a .NET generic host, the same way in every service. Everything is in the
`Meadowlark.Foundation.Hosting` namespace; registration is in `Meadowlark.Foundation.Hosting.DependencyInjection`.

- **Scheduled jobs.** Implement `IScheduledJob` and register it with
  `services.AddScheduledJob<TJob>(new JobSchedule { Name = "market-sweeper", Description = "...", RetryAfterFailure = ... })`.
  The job is resolved from a scope of its own for each pass, so it takes its dependencies through its constructor;
  state kept between passes belongs in a singleton it depends on. Each pass returns `JobPass.After`, `Every` or
  `Again`. The host waits `StartDelay`, runs the job's optional start step, then its passes; a failed pass is logged,
  recorded and retried after `RetryAfterFailure`. `WaitBeforePass` lets a job hold off during a source's maintenance
  window. `IJobBoard.Snapshot()` shows what each job did last, for a status page.
- **Switching jobs off.** A job is off when its schedule says `Enabled = false`, typically worked out from its own
  configuration, or when its name is in `JobSettings.Off`. The composition root binds `JobSettings` from the `Jobs`
  section, for example `Jobs__Off__0=market-sweeper`. A name no registered job has stops the host at startup.
- **Run-once jobs.** Implement `IRunOnceJob` and register it with `services.AddRunOnceJob<TJob>()`. The host runs it
  once in a scope and then stops. When it throws, the host's `Run` rethrows, so the process exits with a non-zero code.
  A host has at most one; registering a second throws.
- **Step timings.** `IStepTimer.Start` times the steps of a run and logs them as one line when the run is disposed:
  at Information when the run was slower than allowed, else at Debug. A service called within a run starts a section
  of it, and `MarkCurrent` marks a step of whatever is under way in the async flow.

Time comes from the registered `TimeProvider`; `AddHostingServices` registers `TimeProvider.System` when none is.
Tests use `FakeTimeProvider`.
